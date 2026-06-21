using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Pets;

namespace VeterinaryApp.Application.Tests;

public sealed class ClientPetServiceTests
{
    [Fact]
    public async Task ClientService_Search_ReturnsMatchingClients()
    {
        var repository = new InMemoryClientRepository([new Client { Id = 1, FullName = "Ada Lovelace", Phone = "555" }]);
        var service = new ClientService(repository, SignedIn("Receptionist"), new PermissionService());

        var result = await service.SearchAsync("Ada");

        Assert.Single(result);
        Assert.Equal("Ada Lovelace", result[0].FullName);
    }

    [Fact]
    public async Task ClientService_Save_RejectsReadOnlyUser()
    {
        var service = new ClientService(new InMemoryClientRepository([]), SignedIn("ReadOnly"), new PermissionService());

        var result = await service.SaveAsync(new SaveClientRequest(null, "Ada Lovelace", null, null, null, null, null));

        Assert.False(result.Succeeded);
        Assert.Contains("no puede guardar", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PetService_Save_RequiresExistingResponsibleClient()
    {
        var service = new PetService(new InMemoryPetRepository([]), new InMemoryClientRepository([]), SignedIn("Receptionist"), new PermissionService());

        var result = await service.SaveAsync(new SavePetRequest(null, "Mora", Species.DogId, null, null, PetSex.Female, null, null, true, 99));

        Assert.False(result.Succeeded);
        Assert.Contains("cliente responsable", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PetService_Save_PersistsPetForExistingClient()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 10, FullName = "Ada Lovelace" }]);
        var pets = new InMemoryPetRepository([], breeds: [new Breed { Id = 11, Description = "Caniche", SpeciesId = Species.DogId, IsActive = true }]);
        var service = new PetService(pets, clients, SignedIn("Veterinarian"), new PermissionService());

        var result = await service.SaveAsync(new SavePetRequest(null, "Mora", Species.DogId, 11, null, PetSex.Female, "Black", null, true, 10));

        Assert.True(result.Succeeded);
        var stored = Assert.Single(await pets.SearchAsync("Caniche"));
        Assert.Equal(Species.DogId, stored.SpeciesId);
        Assert.Equal(11, stored.BreedId);
        Assert.Equal(Species.DogDescription, stored.Species);
        Assert.Equal("Caniche", stored.Breed);
    }

    [Fact]
    public async Task PetService_Save_RejectsBreedFromDifferentSpecies()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 10, FullName = "Ada Lovelace" }]);
        var pets = new InMemoryPetRepository([], breeds: [new Breed { Id = 21, Description = "Siames", SpeciesId = Species.CatId, IsActive = true }]);
        var service = new PetService(pets, clients, SignedIn("Veterinarian"), new PermissionService());

        var result = await service.SaveAsync(new SavePetRequest(null, "Mora", Species.DogId, 21, null, PetSex.Female, null, null, true, 10));

        Assert.False(result.Succeeded);
        Assert.Contains("no pertenece a la especie", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await pets.SearchAsync("Mora"));
    }

    [Fact]
    public async Task PetService_Save_AllowsEmptyBreed()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 10, FullName = "Ada Lovelace" }]);
        var pets = new InMemoryPetRepository([]);
        var service = new PetService(pets, clients, SignedIn("Veterinarian"), new PermissionService());

        var result = await service.SaveAsync(new SavePetRequest(null, "Mora", Species.DogId, null, null, PetSex.Female, null, null, true, 10));

        Assert.True(result.Succeeded);
        var stored = Assert.Single(await pets.SearchAsync("Perro"));
        Assert.Null(stored.BreedId);
        Assert.Null(stored.Breed);
    }

    [Fact]
    public async Task PetService_Save_RejectsInactiveBreed()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 10, FullName = "Ada Lovelace" }]);
        var pets = new InMemoryPetRepository([], breeds: [new Breed { Id = 31, Description = "Caniche", SpeciesId = Species.DogId, IsActive = false }]);
        var service = new PetService(pets, clients, SignedIn("Veterinarian"), new PermissionService());

        var result = await service.SaveAsync(new SavePetRequest(null, "Mora", Species.DogId, 31, null, PetSex.Female, null, null, true, 10));

        Assert.False(result.Succeeded);
        Assert.Contains("raza activa", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PetService_SaveSpecies_RejectsDuplicateDescription()
    {
        var pets = new InMemoryPetRepository([], species: [
            new Species { Id = Species.DogId, Description = Species.DogDescription, IsActive = true },
            new Species { Id = Species.CatId, Description = Species.CatDescription, IsActive = true },
            new Species { Id = 10, Description = "Ave", IsActive = true }]);
        var service = new PetService(pets, new InMemoryClientRepository([]), SignedIn("Admin"), new PermissionService());

        var result = await service.SaveSpeciesAsync(new SaveSpeciesRequest(null, "Ave", true));

        Assert.False(result.Succeeded);
        Assert.Contains("existe una especie", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PetService_SaveBreed_RejectsDuplicateDescriptionWithinSpecies()
    {
        var pets = new InMemoryPetRepository([], breeds: [new Breed { Id = 41, Description = "Caniche", SpeciesId = Species.DogId, IsActive = true }]);
        var service = new PetService(pets, new InMemoryClientRepository([]), SignedIn("Admin"), new PermissionService());

        var result = await service.SaveBreedAsync(new SaveBreedRequest(null, Species.DogId, "Caniche", true));

        Assert.False(result.Succeeded);
        Assert.Contains("existe una raza", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static ICurrentSession SignedIn(string role)
    {
        var session = new TestSession();
        session.SignIn(new CurrentUser(1, "user", "Test User", role));
        return session;
    }

    private sealed class TestSession : ICurrentSession
    {
        public CurrentUser? User { get; private set; }
        public bool IsAuthenticated => User is not null;
        public void SignIn(CurrentUser user) => User = user;
        public void SignOut() => User = null;
    }

    private sealed class InMemoryClientRepository(List<Client> clients) : IClientRepository
    {
        public Task<IReadOnlyList<Client>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = clients.Where(client => string.IsNullOrWhiteSpace(term) || client.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            return Task.FromResult<IReadOnlyList<Client>>(result);
        }

        public Task<Client?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(clients.SingleOrDefault(client => client.Id == id));

        public Task SaveAsync(Client client, CancellationToken cancellationToken = default)
        {
            if (client.Id == 0)
            {
                client.Id = clients.Count == 0 ? 1 : clients.Max(existing => existing.Id) + 1;
                clients.Add(client);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryPetRepository(List<Pet> pets, List<Species>? species = null, List<Breed>? breeds = null) : IPetRepository
    {
        private readonly List<Species> _species = species ??
        [
            new Species { Id = Species.DogId, Description = Species.DogDescription, IsActive = true },
            new Species { Id = Species.CatId, Description = Species.CatDescription, IsActive = true }
        ];

        private readonly List<Breed> _breeds = breeds ?? [];

        public Task<IReadOnlyList<Pet>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = pets.Where(pet => string.IsNullOrWhiteSpace(term)
                || pet.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || pet.Species.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (pet.Breed?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            return Task.FromResult<IReadOnlyList<Pet>>(result);
        }

        public Task<Pet?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(pets.SingleOrDefault(pet => pet.Id == id));

        public Task<IReadOnlyList<Species>> ListSpeciesAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
        {
            var result = activeOnly ? _species.Where(item => item.IsActive).ToList() : _species.ToList();
            return Task.FromResult<IReadOnlyList<Species>>(result);
        }

        public Task<IReadOnlyList<Breed>> ListBreedsAsync(int speciesId, bool activeOnly = true, CancellationToken cancellationToken = default)
        {
            var query = _breeds.Where(item => item.SpeciesId == speciesId);
            var result = activeOnly ? query.Where(item => item.IsActive).ToList() : query.ToList();
            return Task.FromResult<IReadOnlyList<Breed>>(result);
        }

        public Task<Species?> GetSpeciesByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_species.SingleOrDefault(item => item.Id == id));

        public Task<Breed?> GetBreedByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_breeds.SingleOrDefault(item => item.Id == id));

        public Task<Species?> GetSpeciesByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default)
        {
            var result = _species.SingleOrDefault(item => item.Description == description.Trim() && (!excludingId.HasValue || item.Id != excludingId.Value));
            return Task.FromResult(result);
        }

        public Task<Breed?> GetBreedByDescriptionAsync(int speciesId, string description, int? excludingId = null, CancellationToken cancellationToken = default)
        {
            var result = _breeds.SingleOrDefault(item => item.SpeciesId == speciesId && item.Description == description.Trim() && (!excludingId.HasValue || item.Id != excludingId.Value));
            return Task.FromResult(result);
        }

        public Task SaveSpeciesAsync(Species species, CancellationToken cancellationToken = default)
        {
            if (species.Id == 0)
            {
                species.Id = _species.Count == 0 ? 1 : _species.Max(existing => existing.Id) + 1;
                _species.Add(species);
                return Task.CompletedTask;
            }

            var existing = _species.Single(item => item.Id == species.Id);
            existing.Description = species.Description;
            existing.IsActive = species.IsActive;
            return Task.CompletedTask;
        }

        public Task SaveBreedAsync(Breed breed, CancellationToken cancellationToken = default)
        {
            if (breed.Id == 0)
            {
                breed.Id = _breeds.Count == 0 ? 1 : _breeds.Max(existing => existing.Id) + 1;
                _breeds.Add(breed);
                return Task.CompletedTask;
            }

            var existing = _breeds.Single(item => item.Id == breed.Id);
            existing.SpeciesId = breed.SpeciesId;
            existing.Description = breed.Description;
            existing.IsActive = breed.IsActive;
            return Task.CompletedTask;
        }

        public Task SaveAsync(Pet pet, CancellationToken cancellationToken = default)
        {
            var species = _species.Single(item => item.Id == pet.SpeciesId);
            var breed = pet.BreedId.HasValue ? _breeds.Single(item => item.Id == pet.BreedId.Value) : null;
            pet.SpeciesLookup = species;
            pet.LegacySpecies = species.Description;
            pet.BreedLookup = breed;
            pet.LegacyBreed = breed?.Description;

            if (pet.Id == 0)
            {
                pet.Id = pets.Count == 0 ? 1 : pets.Max(existing => existing.Id) + 1;
                pets.Add(pet);
                return Task.CompletedTask;
            }

            var existing = pets.SingleOrDefault(item => item.Id == pet.Id);
            if (existing is not null)
            {
                existing.Name = pet.Name;
                existing.SpeciesId = pet.SpeciesId;
                existing.SpeciesLookup = pet.SpeciesLookup;
                existing.LegacySpecies = pet.LegacySpecies;
                existing.BreedId = pet.BreedId;
                existing.BreedLookup = pet.BreedLookup;
                existing.LegacyBreed = pet.LegacyBreed;
                existing.BirthDate = pet.BirthDate;
                existing.Sex = pet.Sex;
                existing.Color = pet.Color;
                existing.Observations = pet.Observations;
                existing.IsActive = pet.IsActive;
                existing.ClientId = pet.ClientId;
            }

            return Task.CompletedTask;
        }
    }
}
