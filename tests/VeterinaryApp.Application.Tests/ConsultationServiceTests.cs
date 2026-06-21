using VeterinaryApp.Application;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Consultations;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Tests;

public sealed class ConsultationServiceTests
{
    [Fact]
    public async Task SaveAsync_CreatesStandaloneConsultation()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian");

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            pet.Id,
            null,
            veterinarian.Id,
            new DateTime(2026, 6, 25, 11, 30, 0),
            "Annual check",
            "Healthy",
            "Routine care",
            "No observations",
            125.50m,
            []));

        Assert.True(result.Succeeded);
        var saved = await repository.GetByIdAsync(result.Value);
        Assert.NotNull(saved);
        Assert.Equal(pet.Id, saved!.PetId);
        Assert.Equal(veterinarian.Id, saved.VeterinarianUserId);
        Assert.Null(saved.AppointmentId);
        Assert.Equal(125.50m, saved.Fee);
        Assert.Empty(saved.ProductUsages);
    }

    [Fact]
    public async Task GetAsync_ReturnsConsultationProductUsages()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var product = new Product { Id = 15, Description = "Bandage", CurrentStock = 20, MinimumStock = 5, CostPrice = 3m, SalePrice = 5m, ProductTypeId = 1, SupplierId = 1, IsActive = true };
        var repository = new InMemoryConsultationRepository([
            new Consultation
            {
                Id = 1,
                PetId = pet.Id,
                Pet = pet,
                VeterinarianUserId = veterinarian.Id,
                Veterinarian = veterinarian,
                PerformedAt = new DateTime(2026, 6, 25, 11, 30, 0),
                Symptoms = "Annual check",
                Fee = 125.50m,
                ProductUsages = [new ConsultationProductUsage { Id = 2, ConsultationId = 1, ProductId = product.Id, Product = product, Quantity = 3 }]
            }
        ]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian");

        var details = await service.GetAsync(1);

        Assert.NotNull(details);
        var usage = Assert.Single(details!.ProductUsages);
        Assert.Equal(product.Id, usage.ProductId);
        Assert.Equal("Bandage", usage.ProductDescription);
        Assert.Equal(3, usage.Quantity);
        Assert.True(usage.ProductIsActive);
    }

    [Fact]
    public async Task ListByPetAsync_ReturnsSelectedPetConsultations()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var selectedPet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var otherPet = CreatePet(11, "Luna", client, Species.CatId, Species.CatDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var repository = new InMemoryConsultationRepository([
            new Consultation
            {
                Id = 1,
                PetId = selectedPet.Id,
                Pet = selectedPet,
                VeterinarianUserId = veterinarian.Id,
                Veterinarian = veterinarian,
                PerformedAt = new DateTime(2026, 6, 24, 9, 0, 0),
                Symptoms = "Earlier selected pet consultation",
                Fee = 80m
            },
            new Consultation
            {
                Id = 2,
                PetId = otherPet.Id,
                Pet = otherPet,
                VeterinarianUserId = veterinarian.Id,
                Veterinarian = veterinarian,
                PerformedAt = new DateTime(2026, 6, 25, 9, 0, 0),
                Symptoms = "Other pet consultation",
                Fee = 70m
            },
            new Consultation
            {
                Id = 3,
                PetId = selectedPet.Id,
                Pet = selectedPet,
                VeterinarianUserId = veterinarian.Id,
                Veterinarian = veterinarian,
                PerformedAt = new DateTime(2026, 6, 26, 9, 0, 0),
                Symptoms = "Latest selected pet consultation",
                Fee = 95m
            }
        ]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([selectedPet, otherPet]), new InMemoryUserRepository([veterinarian]), "Veterinarian");

        var results = await service.ListByPetAsync(selectedPet.Id);

        Assert.Equal(1, repository.ListByPetCallCount);
        Assert.Equal(selectedPet.Id, repository.LastListedPetId);
        Assert.Equal([3, 1], results.Select(result => result.Id));
        Assert.All(results, result => Assert.Equal("Mora", result.PetName));
        Assert.All(results, result => Assert.Equal("Ada Lovelace", result.ClientName));
        Assert.All(results, result => Assert.Equal("Dr. House", result.VeterinarianName));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    public async Task ListByPetAsync_ReturnsEmptyForInvalidOrMissingPet(int petId)
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var repository = new InMemoryConsultationRepository([
            new Consultation
            {
                Id = 1,
                PetId = pet.Id,
                Pet = pet,
                VeterinarianUserId = veterinarian.Id,
                Veterinarian = veterinarian,
                PerformedAt = new DateTime(2026, 6, 26, 9, 0, 0),
                Symptoms = "Selected pet consultation",
                Fee = 95m
            }
        ]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian");

        var results = await service.ListByPetAsync(petId);

        Assert.Empty(results);
        Assert.Equal(0, repository.ListByPetCallCount);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(10, -1)]
    public async Task SaveAsync_RejectsMissingPetOrNegativeFee(int petId, decimal fee)
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Admin");

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            petId,
            null,
            veterinarian.Id,
            new DateTime(2026, 6, 25, 11, 30, 0),
            "Annual check",
            null,
            null,
            null,
            fee,
            []));

        Assert.False(result.Succeeded);
        Assert.Empty(repository.Items);
    }

    [Theory]
    [InlineData(AppointmentStatus.Canceled)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task SaveAsync_RejectsCanceledOrNoShowAppointment(AppointmentStatus status)
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var appointment = new Appointment
        {
            Id = 8,
            ClientId = client.Id,
            Client = client,
            AssignedDoctorUserId = veterinarian.Id,
            AssignedDoctor = veterinarian,
            ScheduledAt = new DateTime(2026, 6, 24, 10, 0, 0),
            Motive = "Follow-up",
            Status = status,
            AttendingPets = [new AppointmentPet { AppointmentId = 8, PetId = pet.Id, Pet = pet }]
        };

        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([appointment]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian");

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            pet.Id,
            appointment.Id,
            veterinarian.Id,
            new DateTime(2026, 6, 25, 11, 30, 0),
            "Annual check",
            null,
            null,
            null,
            90m,
            []));

        Assert.False(result.Succeeded);
        Assert.Contains("cancelado", result.ErrorMessage + " ausente", StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task SaveAsync_RejectsAppointmentThatDoesNotIncludeSelectedPet()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var selectedPet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var otherPet = CreatePet(11, "Luna", client, Species.CatId, Species.CatDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var appointment = new Appointment
        {
            Id = 8,
            ClientId = client.Id,
            Client = client,
            AssignedDoctorUserId = veterinarian.Id,
            AssignedDoctor = veterinarian,
            ScheduledAt = new DateTime(2026, 6, 24, 10, 0, 0),
            Motive = "Follow-up",
            Status = AppointmentStatus.Scheduled,
            AttendingPets = [new AppointmentPet { AppointmentId = 8, PetId = otherPet.Id, Pet = otherPet }]
        };

        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(
            repository,
            new InMemoryAppointmentRepository([appointment]),
            new InMemoryPetRepository([selectedPet, otherPet]),
            new InMemoryUserRepository([veterinarian]),
            "Veterinarian");

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            selectedPet.Id,
            appointment.Id,
            veterinarian.Id,
            new DateTime(2026, 6, 25, 11, 30, 0),
            "Annual check",
            null,
            null,
            null,
            90m,
            []));

        Assert.False(result.Succeeded);
        Assert.Contains("debe incluir a la mascota elegida", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task SaveAsync_BlocksReadOnlyMutation()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "ReadOnly");

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            pet.Id,
            null,
            veterinarian.Id,
            new DateTime(2026, 6, 25, 11, 30, 0),
            "Annual check",
            null,
            null,
            null,
            90m,
            []));

        Assert.False(result.Succeeded);
        Assert.Contains("no puede guardar consultas", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task SaveAsync_DecrementsStockWhenCreatingUsage()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var product = CreateProduct(15, "Bandage", 20);
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([product]));

        var result = await service.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(product.Id, 3)]));

        Assert.True(result.Succeeded);
        Assert.Equal(-3, repository.LastStockDeltas[product.Id]);
        var savedUsage = Assert.Single(repository.Items.Single().ProductUsages);
        Assert.Equal(product.Id, savedUsage.ProductId);
        Assert.Equal(3, savedUsage.Quantity);
    }

    [Fact]
    public async Task SaveAsync_ComputesEditDeltasAndRestoresRemovedUsage()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var bandage = CreateProduct(15, "Bandage", 20);
        var syringe = CreateProduct(16, "Syringe", 10);
        var repository = new InMemoryConsultationRepository([
            new Consultation
            {
                Id = 4,
                PetId = pet.Id,
                Pet = pet,
                VeterinarianUserId = veterinarian.Id,
                Veterinarian = veterinarian,
                PerformedAt = new DateTime(2026, 6, 25, 11, 30, 0),
                Symptoms = "Annual check",
                Fee = 90m,
                ProductUsages = [
                    new ConsultationProductUsage { ConsultationId = 4, ProductId = bandage.Id, Product = bandage, Quantity = 5 },
                    new ConsultationProductUsage { ConsultationId = 4, ProductId = syringe.Id, Product = syringe, Quantity = 2 }]
            }
        ]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([bandage, syringe]));

        var result = await service.SaveAsync(CreateRequest(4, pet.Id, veterinarian.Id, [new(bandage.Id, 7)]));

        Assert.True(result.Succeeded);
        Assert.Equal(-2, repository.LastStockDeltas[bandage.Id]);
        Assert.Equal(2, repository.LastStockDeltas[syringe.Id]);
        var savedUsage = Assert.Single(repository.Items.Single().ProductUsages);
        Assert.Equal(7, savedUsage.Quantity);
    }

    [Fact]
    public async Task SaveAsync_AggregatesDuplicateUsageLines()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var product = CreateProduct(15, "Bandage", 20);
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([product]));

        var result = await service.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(product.Id, 2), new(product.Id, 3)]));

        Assert.True(result.Succeeded);
        Assert.Equal(-5, repository.LastStockDeltas[product.Id]);
        Assert.Equal(5, Assert.Single(repository.Items.Single().ProductUsages).Quantity);
    }

    [Fact]
    public async Task SaveAsync_PersistsUsageLinesWithoutChangingExplicitFee()
    {
        var client = new Client { Id = 7, FullName = "Ada Lovelace" };
        var pet = CreatePet(10, "Mora", client, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var bandage = CreateProduct(15, "Bandage", 20);
        var syringe = CreateProduct(16, "Syringe", 10);
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([bandage, syringe]));

        var result = await service.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(bandage.Id, 2), new(syringe.Id, 1)]));

        Assert.True(result.Succeeded);
        var saved = Assert.Single(repository.Items);
        Assert.Equal(90m, saved.Fee);
        Assert.Collection(
            saved.ProductUsages.OrderBy(usage => usage.ProductId),
            usage =>
            {
                Assert.Equal(bandage.Id, usage.ProductId);
                Assert.Equal(2, usage.Quantity);
            },
            usage =>
            {
                Assert.Equal(syringe.Id, usage.ProductId);
                Assert.Equal(1, usage.Quantity);
            });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task SaveAsync_RejectsInvalidUsageQuantity(int quantity)
    {
        var pet = CreatePet(10, "Mora", new Client { Id = 7, FullName = "Ada Lovelace" }, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var product = CreateProduct(15, "Bandage", 20);
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([product]));

        var result = await service.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(product.Id, quantity)]));

        Assert.False(result.Succeeded);
        Assert.Contains("mayor a cero", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task SaveAsync_RejectsInactiveOrMissingProducts()
    {
        var pet = CreatePet(10, "Mora", new Client { Id = 7, FullName = "Ada Lovelace" }, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var inactive = CreateProduct(15, "Bandage", 20, isActive: false);
        var inactiveService = CreateService(new InMemoryConsultationRepository([]), new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([inactive]));
        var missingService = CreateService(new InMemoryConsultationRepository([]), new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([]));

        var inactiveResult = await inactiveService.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(inactive.Id, 1)]));
        var missingResult = await missingService.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(99, 1)]));

        Assert.False(inactiveResult.Succeeded);
        Assert.Contains("activos", inactiveResult.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(missingResult.Succeeded);
        Assert.Contains("no existe", missingResult.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveAsync_RejectsNegativeStock()
    {
        var pet = CreatePet(10, "Mora", new Client { Id = 7, FullName = "Ada Lovelace" }, Species.DogId, Species.DogDescription);
        var veterinarian = CreateVeterinarian(3, "dr.house", "Dr. House");
        var product = CreateProduct(15, "Bandage", 2);
        var repository = new InMemoryConsultationRepository([]);
        var service = CreateService(repository, new InMemoryAppointmentRepository([]), new InMemoryPetRepository([pet]), new InMemoryUserRepository([veterinarian]), "Veterinarian", new InMemoryProductRepository([product]));

        var result = await service.SaveAsync(CreateRequest(null, pet.Id, veterinarian.Id, [new(product.Id, 3)]));

        Assert.False(result.Succeeded);
        Assert.Contains("stock suficiente", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    private static ConsultationService CreateService(
        IConsultationRepository consultations,
        IAppointmentRepository appointments,
        IPetRepository pets,
        IUserRepository users,
        string role,
        IProductRepository? products = null) =>
        new(consultations, appointments, pets, products ?? new InMemoryProductRepository([]), users, SignedIn(role), new PermissionService());

    private static SaveConsultationRequest CreateRequest(int? id, int petId, int veterinarianId, IReadOnlyList<SaveConsultationProductUsage> usages) =>
        new(id, petId, null, veterinarianId, new DateTime(2026, 6, 25, 11, 30, 0), "Annual check", null, null, null, 90m, usages);

    private static Product CreateProduct(int id, string description, int currentStock, bool isActive = true) =>
        new() { Id = id, Description = description, ProductTypeId = 1, SupplierId = 1, CostPrice = 1m, SalePrice = 2m, CurrentStock = currentStock, MinimumStock = 1, IsActive = isActive };

    private static Pet CreatePet(int id, string name, Client client, int speciesId, string speciesDescription) =>
        new()
        {
            Id = id,
            Name = name,
            ClientId = client.Id,
            Client = client,
            SpeciesId = speciesId,
            SpeciesLookup = new Species { Id = speciesId, Description = speciesDescription, IsActive = true },
            LegacySpecies = speciesDescription
        };

    private static ICurrentSession SignedIn(string role)
    {
        var session = new TestSession();
        session.SignIn(new CurrentUser(1, "user", "Test User", role));
        return session;
    }

    private static AppUser CreateVeterinarian(int id, string username, string displayName) =>
        new()
        {
            Id = id,
            Username = username,
            DisplayName = displayName,
            PasswordHash = "hash",
            IsActive = true,
            RoleId = (int)RoleName.Veterinarian,
            Role = new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" }
        };

    private sealed class TestSession : ICurrentSession
    {
        public CurrentUser? User { get; private set; }
        public bool IsAuthenticated => User is not null;
        public void SignIn(CurrentUser user) => User = user;
        public void SignOut() => User = null;
    }

    private sealed class InMemoryConsultationRepository(List<Consultation> seedConsultations) : IConsultationRepository
    {
        public List<Consultation> Items { get; } = seedConsultations;
        public IReadOnlyDictionary<int, int> LastStockDeltas { get; private set; } = new Dictionary<int, int>();
        public int ListByPetCallCount { get; private set; }
        public int? LastListedPetId { get; private set; }

        public Task<IReadOnlyList<Consultation>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = Items.Where(consultation =>
                string.IsNullOrWhiteSpace(term)
                || consultation.Symptoms.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (consultation.Pet != null && consultation.Pet.Name.Contains(term, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            return Task.FromResult<IReadOnlyList<Consultation>>(result);
        }

        public Task<IReadOnlyList<Consultation>> ListByPetAsync(int petId, CancellationToken cancellationToken = default)
        {
            ListByPetCallCount++;
            LastListedPetId = petId;

            var result = Items
                .Where(consultation => consultation.PetId == petId)
                .OrderByDescending(consultation => consultation.PerformedAt)
                .ThenByDescending(consultation => consultation.Id)
                .ToList();

            return Task.FromResult<IReadOnlyList<Consultation>>(result);
        }

        public Task<Consultation?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(consultation => consultation.Id == id));

        public Task SaveAsync(Consultation consultation, CancellationToken cancellationToken = default)
        {
            var existing = Items.SingleOrDefault(current => current.Id == consultation.Id);
            if (existing is null)
            {
                consultation.Id = consultation.Id == 0 ? (Items.Count == 0 ? 1 : Items.Max(current => current.Id) + 1) : consultation.Id;
                Items.Add(consultation);
                return Task.CompletedTask;
            }

            existing.PetId = consultation.PetId;
            existing.Pet = consultation.Pet;
            existing.AppointmentId = consultation.AppointmentId;
            existing.Appointment = consultation.Appointment;
            existing.VeterinarianUserId = consultation.VeterinarianUserId;
            existing.Veterinarian = consultation.Veterinarian;
            existing.PerformedAt = consultation.PerformedAt;
            existing.Symptoms = consultation.Symptoms;
            existing.Diagnosis = consultation.Diagnosis;
            existing.Treatment = consultation.Treatment;
            existing.Observations = consultation.Observations;
            existing.Fee = consultation.Fee;
            existing.ProductUsages = consultation.ProductUsages;
            return Task.CompletedTask;
        }

        public Task SaveWithProductUsageAsync(
            Consultation consultation,
            IReadOnlyList<ConsultationProductUsage> productUsages,
            IReadOnlyDictionary<int, int> stockDeltas,
            CancellationToken cancellationToken = default)
        {
            consultation.ProductUsages = productUsages.ToList();
            LastStockDeltas = stockDeltas.ToDictionary();
            return SaveAsync(consultation, cancellationToken);
        }
    }

    private sealed class InMemoryProductRepository(List<Product> products) : IProductRepository
    {
        public Task<IReadOnlyList<Product>> SearchAsync(string? term, bool lowStockOnly = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Product>>(products);

        public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(products.SingleOrDefault(product => product.Id == id));

        public Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Product>>(products.Where(product => ids.Contains(product.Id)).ToList());

        public Task<IReadOnlyList<ProductType>> ListTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ProductType>>([]);
        public Task<ProductType?> GetTypeByIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult<ProductType?>(null);
        public Task<ProductType?> GetActiveTypeByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default) => Task.FromResult<ProductType?>(null);
        public Task<IReadOnlyList<Supplier>> ListSuppliersAsync(bool activeOnly = true, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Supplier>>([]);
        public Task<Supplier?> GetSupplierByIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult<Supplier?>(null);
        public Task<Supplier?> GetActiveSupplierByNameAsync(string name, int? excludingId = null, CancellationToken cancellationToken = default) => Task.FromResult<Supplier?>(null);
        public Task SaveProductAsync(Product product, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveTypeAsync(ProductType type, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveSupplierAsync(Supplier supplier, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryAppointmentRepository(List<Appointment> appointments) : IAppointmentRepository
    {
        public Task<IReadOnlyList<Appointment>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = appointments.Where(appointment => string.IsNullOrWhiteSpace(term) || appointment.Motive.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            return Task.FromResult<IReadOnlyList<Appointment>>(result);
        }

        public Task<Appointment?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(appointments.SingleOrDefault(appointment => appointment.Id == id));

        public Task<IReadOnlyList<Appointment>> GetConsultationCandidatesAsync(int petId, CancellationToken cancellationToken = default)
        {
            var result = appointments
                .Where(appointment => appointment.AttendingPets.Any(attendingPet => attendingPet.PetId == petId))
                .OrderByDescending(appointment => appointment.ScheduledAt)
                .ThenByDescending(appointment => appointment.Id)
                .ToList();

            return Task.FromResult<IReadOnlyList<Appointment>>(result);
        }

        public Task<IReadOnlyList<DateTime>> GetBookedSlotsAsync(int veterinarianUserId, DateOnly day, int? excludingAppointmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DateTime>>([]);

        public Task<bool> ExistsConflictAsync(int veterinarianUserId, DateTime scheduledAt, int? excludingAppointmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task SaveAsync(Appointment appointment, CancellationToken cancellationToken = default)
        {
            var existing = appointments.SingleOrDefault(current => current.Id == appointment.Id);
            if (existing is null)
            {
                appointment.Id = appointment.Id == 0 ? (appointments.Count == 0 ? 1 : appointments.Max(current => current.Id) + 1) : appointment.Id;
                appointments.Add(appointment);
                return Task.CompletedTask;
            }

            existing.ClientId = appointment.ClientId;
            existing.Client = appointment.Client;
            existing.ScheduledAt = appointment.ScheduledAt;
            existing.Motive = appointment.Motive;
            existing.AssignedDoctorUserId = appointment.AssignedDoctorUserId;
            existing.AssignedDoctor = appointment.AssignedDoctor;
            existing.Status = appointment.Status;
            existing.AttendingPets = appointment.AttendingPets;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryPetRepository(List<Pet> pets) : IPetRepository
    {
        public Task<IReadOnlyList<Pet>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = pets.Where(pet => string.IsNullOrWhiteSpace(term) || pet.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            return Task.FromResult<IReadOnlyList<Pet>>(result);
        }

        public Task<Pet?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(pets.SingleOrDefault(pet => pet.Id == id));

        public Task<IReadOnlyList<Species>> ListSpeciesAsync(bool activeOnly = true, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Species>>([
                new Species { Id = Species.DogId, Description = Species.DogDescription, IsActive = true },
                new Species { Id = Species.CatId, Description = Species.CatDescription, IsActive = true }
            ]);

        public Task<IReadOnlyList<Breed>> ListBreedsAsync(int speciesId, bool activeOnly = true, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Breed>>([]);

        public Task<Species?> GetSpeciesByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id switch
            {
                Species.DogId => new Species { Id = Species.DogId, Description = Species.DogDescription, IsActive = true },
                Species.CatId => new Species { Id = Species.CatId, Description = Species.CatDescription, IsActive = true },
                _ => null
            });

        public Task<Breed?> GetBreedByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Breed?>(null);

        public Task<Species?> GetSpeciesByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<Species?>(null);

        public Task<Breed?> GetBreedByDescriptionAsync(int speciesId, string description, int? excludingId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<Breed?>(null);

        public Task SaveSpeciesAsync(Species species, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveBreedAsync(Breed breed, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveAsync(Pet pet, CancellationToken cancellationToken = default)
        {
            if (pet.Id == 0)
            {
                pet.Id = pets.Count == 0 ? 1 : pets.Max(existing => existing.Id) + 1;
                pets.Add(pet);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryUserRepository(List<AppUser> users) : IUserRepository
    {
        public Task<AppUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(users.SingleOrDefault(user => user.Username.Equals(username, StringComparison.OrdinalIgnoreCase)));

        public Task<AppUser?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(users.SingleOrDefault(user => user.Id == id));

        public Task<IReadOnlyList<AppUser>> GetActiveVeterinariansAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AppUser>>(users.Where(user => user.IsActive && user.Role?.Name == RoleName.Veterinarian).ToList());
    }
}
