using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Pets;

namespace VeterinaryApp.Application.Pets;

public sealed class PetService(IPetRepository pets, IClientRepository clients, ICurrentSession session, IPermissionService permissions)
{
    public async Task<IReadOnlyList<PetSummary>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var results = await pets.SearchAsync(term, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<IReadOnlyList<PetLookupOption>> ListSpeciesAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var species = await pets.ListSpeciesAsync(activeOnly, cancellationToken);
        return species.Select(item => new PetLookupOption(item.Id, item.Description, item.IsActive)).ToList();
    }

    public async Task<IReadOnlyList<PetLookupOption>> ListBreedsAsync(int speciesId, bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        if (speciesId <= 0)
        {
            return [];
        }

        var breeds = await pets.ListBreedsAsync(speciesId, activeOnly, cancellationToken);
        return breeds.Select(item => new PetLookupOption(item.Id, item.Description, item.IsActive)).ToList();
    }

    public async Task<SaveResult<int>> SaveSpeciesAsync(SaveSpeciesRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("especies");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        var description = Species.CanonicalizeDescription(request.Description);
        if (string.IsNullOrWhiteSpace(description))
        {
            return SaveResult<int>.Failure("La descripción de la especie es obligatoria.");
        }

        if (await pets.GetSpeciesByDescriptionAsync(description, request.Id, cancellationToken) is not null)
        {
            return SaveResult<int>.Failure("Ya existe una especie con esa descripción.");
        }

        var species = new Species { Description = description };
        if (request.Id is > 0)
        {
            species = await pets.GetSpeciesByIdAsync(request.Id.GetValueOrDefault(), cancellationToken) ?? species;
            if (species.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró la especie.");
            }
        }

        species.Description = description;
        species.IsActive = request.IsActive;
        await pets.SaveSpeciesAsync(species, cancellationToken);
        return SaveResult<int>.Success(species.Id);
    }

    public async Task<SaveResult<int>> SaveBreedAsync(SaveBreedRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("razas");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        if (request.SpeciesId <= 0)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar una especie.");
        }

        var species = await pets.GetSpeciesByIdAsync(request.SpeciesId, cancellationToken);
        if (species is null)
        {
            return SaveResult<int>.Failure("La especie seleccionada no existe.");
        }

        var description = Normalize(request.Description);
        if (string.IsNullOrWhiteSpace(description))
        {
            return SaveResult<int>.Failure("La descripción de la raza es obligatoria.");
        }

        if (await pets.GetBreedByDescriptionAsync(request.SpeciesId, description, request.Id, cancellationToken) is not null)
        {
            return SaveResult<int>.Failure("Ya existe una raza con esa descripción para la especie seleccionada.");
        }

        var breed = new Breed { SpeciesId = request.SpeciesId, Description = description };
        if (request.Id is > 0)
        {
            breed = await pets.GetBreedByIdAsync(request.Id.GetValueOrDefault(), cancellationToken) ?? breed;
            if (breed.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró la raza.");
            }
        }

        breed.SpeciesId = species.Id;
        breed.Species = species;
        breed.Description = description;
        breed.IsActive = request.IsActive;
        await pets.SaveBreedAsync(breed, cancellationToken);
        return SaveResult<int>.Success(breed.Id);
    }

    public async Task<PetDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var pet = await pets.GetByIdAsync(id, cancellationToken);
        return pet is null ? null : ToDetails(pet);
    }

    public async Task<SaveResult<int>> SaveAsync(SavePetRequest request, CancellationToken cancellationToken = default)
    {
        var role = session.User?.Role;
        if (role is null || !permissions.CanMutatePets(role))
        {
            return SaveResult<int>.Failure("El usuario actual no puede guardar mascotas.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return SaveResult<int>.Failure("El nombre de la mascota es obligatorio.");
        }

        var species = await ResolveSpeciesAsync(request, cancellationToken);
        if (request.SpeciesId <= 0 && string.IsNullOrWhiteSpace(request.SpeciesDescription))
        {
            return SaveResult<int>.Failure("La especie de la mascota es obligatoria.");
        }

        if (species is null || !species.IsActive)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar una especie activa.");
        }

        var breedResult = await ResolveBreedAsync(request, species.Id, cancellationToken);
        if (!breedResult.Succeeded)
        {
            return SaveResult<int>.Failure(breedResult.ErrorMessage);
        }

        if (request.ClientId <= 0 || await clients.GetByIdAsync(request.ClientId, cancellationToken) is null)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar un cliente responsable.");
        }

        var pet = new Pet { Name = request.Name.Trim(), SpeciesId = species.Id, ClientId = request.ClientId };
        if (request.Id is > 0)
        {
            var existingPet = await pets.GetByIdAsync(request.Id.GetValueOrDefault(), cancellationToken);
            if (existingPet is null)
            {
                return SaveResult<int>.Failure("No se encontró la mascota.");
            }

            pet = existingPet;
        }

        pet.Name = request.Name.Trim();
        pet.SpeciesId = species.Id;
        pet.SpeciesLookup = species;
        pet.LegacySpecies = species.Description;
        pet.BreedId = breedResult.Value?.Id;
        pet.BreedLookup = breedResult.Value;
        pet.LegacyBreed = breedResult.Value?.Description;
        pet.BirthDate = request.BirthDate;
        pet.Sex = request.Sex;
        pet.Color = Normalize(request.Color);
        pet.Observations = Normalize(request.Observations);
        pet.IsActive = request.IsActive;
        pet.ClientId = request.ClientId;

        await pets.SaveAsync(pet, cancellationToken);
        return SaveResult<int>.Success(pet.Id);
    }

    private static PetSummary ToSummary(Pet pet) =>
        new(pet.Id, pet.Name, pet.SpeciesId, ResolveSpeciesDisplay(pet), pet.BreedId, ResolveBreedDisplay(pet), TraducirSexo(pet.Sex), pet.Client?.FullName ?? string.Empty, pet.IsActive);

    private static PetDetails ToDetails(Pet pet) =>
        new(pet.Id, pet.Name, pet.SpeciesId, ResolveSpeciesDisplay(pet), pet.BreedId, ResolveBreedDisplay(pet), pet.BirthDate, pet.Sex, pet.Color, pet.Observations, pet.IsActive, pet.ClientId, pet.Client?.FullName ?? string.Empty);

    private async Task<Species?> ResolveSpeciesAsync(SavePetRequest request, CancellationToken cancellationToken)
    {
        if (request.SpeciesId > 0)
        {
            return await pets.GetSpeciesByIdAsync(request.SpeciesId, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(request.SpeciesDescription))
        {
            return null;
        }

        return (await pets.ListSpeciesAsync(false, cancellationToken))
            .SingleOrDefault(species => string.Equals(species.Description, request.SpeciesDescription.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private async Task<SaveResult<Breed?>> ResolveBreedAsync(SavePetRequest request, int speciesId, CancellationToken cancellationToken)
    {
        if (request.BreedId is > 0)
        {
            var selectedBreed = await pets.GetBreedByIdAsync(request.BreedId.Value, cancellationToken);
            if (selectedBreed is null)
            {
                return SaveResult<Breed?>.Failure("La raza seleccionada no existe.");
            }

            if (!selectedBreed.IsActive)
            {
                return SaveResult<Breed?>.Failure("Solo se puede seleccionar una raza activa.");
            }

            if (selectedBreed.SpeciesId != speciesId)
            {
                return SaveResult<Breed?>.Failure("La raza seleccionada no pertenece a la especie elegida.");
            }

            return SaveResult<Breed?>.Success(selectedBreed);
        }

        if (string.IsNullOrWhiteSpace(request.BreedDescription))
        {
            return SaveResult<Breed?>.Success(null);
        }

        var breed = (await pets.ListBreedsAsync(speciesId, false, cancellationToken))
            .SingleOrDefault(item => string.Equals(item.Description, request.BreedDescription.Trim(), StringComparison.OrdinalIgnoreCase));

        if (breed is null)
        {
            return SaveResult<Breed?>.Failure("La raza seleccionada no pertenece a la especie elegida.");
        }

        if (!breed.IsActive)
        {
            return SaveResult<Breed?>.Failure("Solo se puede seleccionar una raza activa.");
        }

        return SaveResult<Breed?>.Success(breed);
    }

    private static string ResolveSpeciesDisplay(Pet pet) => pet.SpeciesLookup?.Description ?? pet.LegacySpecies ?? string.Empty;

    private static string? ResolveBreedDisplay(Pet pet) => pet.BreedLookup?.Description ?? pet.LegacyBreed;

    private string? ValidateMutationPermission(string noun)
    {
        var role = session.User?.Role;
        return role is null || !permissions.CanMutateProducts(role)
            ? $"El usuario actual no puede guardar {noun}."
            : null;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string TraducirSexo(PetSex sex) => sex switch
    {
        PetSex.Female => "Hembra",
        PetSex.Male => "Macho",
        _ => "No especificado"
    };
}





