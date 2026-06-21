using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Consultations;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Sales;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Infrastructure.Persistence;

public sealed class SeedData(
    IPasswordHasher passwordHasher,
    Func<VeterinaryDbContext, CancellationToken, Task>? beforeMarkDemoSeedCompleted = null)
{
    public const string DemoSeedKey = "demo-seed/v1";
    public const string ExpandedDemoSeedKey = "demo-seed/v2-expanded-business";
    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin123!";
    public const string DemoPassword = "Demo123!";
    public const string ReceptionDemoUsername = "reception.demo";
    public const string ReadOnlyDemoUsername = "readonly.demo";
    public const string VeterinarianVegaUsername = "vet.vega";
    public const string VeterinarianLeeUsername = "vet.lee";

    private static readonly DemoUserSeed[] DemoUsers =
    [
        new(ReceptionDemoUsername, "Reception Demo", RoleName.Receptionist, DemoPassword),
        new(ReadOnlyDemoUsername, "ReadOnly Demo", RoleName.ReadOnly, DemoPassword),
        new(VeterinarianVegaUsername, "Dr. Vega", RoleName.Veterinarian, DemoPassword),
        new(VeterinarianLeeUsername, "Dr. Lee", RoleName.Veterinarian, DemoPassword)
    ];

    private static readonly DemoClientSeed[] DemoClients =
    [
        new("Ana Perez", "30111222", "555-1000"),
        new("Bruno Diaz", "27888999", "555-2000"),
        new("Carla Gomez", "33444555", "555-3000")
    ];

    private static readonly DemoPetSeed[] DemoPets =
    [
        new("30111222", "Mora", Species.DogDescription, PetSex.Female),
        new("30111222", "Toby", Species.DogDescription, PetSex.Male),
        new("27888999", "Luna", Species.CatDescription, PetSex.Female),
        new("33444555", "Simba", Species.DogDescription, PetSex.Male)
    ];

    private static readonly DemoSpeciesSeed[] DemoSpecies =
    [
        new(Species.DogId, Species.DogDescription),
        new(Species.CatId, Species.CatDescription)
    ];

    private static readonly DemoAppointmentSeed[] DemoAppointments =
    [
        new(VeterinarianVegaUsername, "30111222", ["Mora", "Toby"], 0, 9, "Annual vaccines", AppointmentStatus.Scheduled),
        new(VeterinarianLeeUsername, "27888999", ["Luna"], 1, 11, "Nutrition follow-up", AppointmentStatus.Completed),
        new(VeterinarianVegaUsername, "33444555", ["Simba"], 2, 15, "Skin control", AppointmentStatus.Scheduled)
    ];

    private static readonly ExpandedDemoProductTypeSeed[] ExpandedDemoProductTypes =
    [
        new("Vaccines"),
        new("Medication"),
        new("Supplies")
    ];

    private static readonly ExpandedDemoSupplierSeed[] ExpandedDemoSuppliers =
    [
        new("VetLife Labs", "555-4100", "orders@vetlife.test", "742 Health Ave"),
        new("AnimalCare Wholesale", "555-4200", "sales@animalcare.test", "81 Supply Road")
    ];

    private static readonly ExpandedDemoProductSeed[] ExpandedDemoProducts =
    [
        new("Canine Distemper Vaccine", "Vaccines", "VetLife Labs", 18.50m, 31.00m, 12, 4),
        new("Feline Dewormer", "Medication", "AnimalCare Wholesale", 9.75m, 18.40m, 20, 6),
        new("Sterile Bandage Pack", "Supplies", "AnimalCare Wholesale", 3.10m, 6.50m, 35, 10),
        new("Otic Cleaner", "Medication", "VetLife Labs", 7.20m, 13.80m, 16, 5)
    ];

    private static readonly ExpandedDemoBreedSeed[] ExpandedDemoBreeds =
    [
        new(Species.DogDescription, "Poodle"),
        new(Species.DogDescription, "Labrador Retriever"),
        new(Species.CatDescription, "Siamese")
    ];

    private static readonly ExpandedDemoPetBreedSeed[] ExpandedDemoPetBreeds =
    [
        new("30111222", "Mora", Species.DogDescription, "Poodle"),
        new("30111222", "Toby", Species.DogDescription, "Labrador Retriever"),
        new("27888999", "Luna", Species.CatDescription, "Siamese")
    ];

    private static readonly ExpandedDemoConsultationSeed[] ExpandedDemoConsultations =
    [
        new("30111222", "Mora", VeterinarianVegaUsername, null, -2, 10, "Pruritus and ear redness", "Allergic dermatitis", "Topical cleaning and home observation", "Recheck in one week if scratching persists", 28000m),
        new("27888999", "Luna", VeterinarianLeeUsername, new DemoAppointmentReference(VeterinarianLeeUsername, 1, 11), 1, 11, "Reduced appetite and mild dehydration", "Digestive upset", "Oral hydration and dewormer", "Client advised to monitor appetite for 48 hours", 25000m)
    ];

    private static readonly ExpandedDemoConsultationUsageSeed[] ExpandedDemoConsultationUsages =
    [
        new("30111222", "Mora", -2, 10, "Otic Cleaner", 1),
        new("30111222", "Mora", -2, 10, "Sterile Bandage Pack", 1),
        new("27888999", "Luna", 1, 11, "Feline Dewormer", 1)
    ];

    private static readonly ExpandedDemoSaleSeed[] ExpandedDemoSales =
    [
        new("30111222", -1, 17, [
            new ExpandedDemoSaleLineSeed("Sterile Bandage Pack", 2),
            new ExpandedDemoSaleLineSeed("Feline Dewormer", 1)
        ]),
        new("33444555", -3, 12, [
            new ExpandedDemoSaleLineSeed("Canine Distemper Vaccine", 1)
        ])
    ];

    public async Task SeedAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken = default)
    {
        await SeedBootstrapAsync(dbContext, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (!await HasCompletedSeedAsync(dbContext, DemoSeedKey, cancellationToken))
        {
            await using var demoTransaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            if (!await HasCompletedSeedAsync(dbContext, DemoSeedKey, cancellationToken))
            {
                await SeedDemoDataOnceAsync(dbContext, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);

                if (beforeMarkDemoSeedCompleted is not null)
                {
                    await beforeMarkDemoSeedCompleted(dbContext, cancellationToken);
                }

                await MarkSeedCompletedAsync(dbContext, DemoSeedKey, cancellationToken);
                await demoTransaction.CommitAsync(cancellationToken);
            }
        }

        if (await HasCompletedSeedAsync(dbContext, ExpandedDemoSeedKey, cancellationToken))
        {
            return;
        }

        await using var expandedTransaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (await HasCompletedSeedAsync(dbContext, ExpandedDemoSeedKey, cancellationToken))
        {
            return;
        }

        await SeedExpandedDemoDataOnceAsync(dbContext, cancellationToken);
        await MarkSeedCompletedAsync(dbContext, ExpandedDemoSeedKey, cancellationToken);
        await expandedTransaction.CommitAsync(cancellationToken);
    }

    private async Task SeedBootstrapAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        await SeedRolesAsync(dbContext, cancellationToken);
        await SeedAdminAsync(dbContext, cancellationToken);
    }

    private static async Task SeedRolesAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        foreach (RoleName roleName in Enum.GetValues<RoleName>())
        {
            var roleId = (int)roleName;
            var exists = await dbContext.Roles.AnyAsync(role => role.Id == roleId, cancellationToken);
            if (!exists)
            {
                dbContext.Roles.Add(new Role
                {
                    Id = roleId,
                    Name = roleName,
                    Description = ObtenerDescripcionRol(roleName)
                });
            }
        }
    }

    private async Task SeedAdminAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Users.AnyAsync(user => user.Username == AdminUsername, cancellationToken);
        if (exists)
        {
            return;
        }

        dbContext.Users.Add(new AppUser
        {
            Username = AdminUsername,
            DisplayName = "Administrador del sistema",
            PasswordHash = passwordHasher.HashPassword(AdminPassword),
            RoleId = (int)RoleName.Admin,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        });
    }

    private static Task<bool> HasCompletedSeedAsync(VeterinaryDbContext dbContext, string key, CancellationToken cancellationToken) =>
        dbContext.SeedRuns.AsNoTracking().AnyAsync(seedRun => seedRun.Key == key, cancellationToken);

    private static async Task MarkSeedCompletedAsync(VeterinaryDbContext dbContext, string key, CancellationToken cancellationToken)
    {
        dbContext.SeedRuns.Add(new SeedRun
        {
            Key = key,
            CompletedAtUtc = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedDemoDataOnceAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        var createdAtUtc = DateTime.UtcNow;
        var speciesByDescription = await ResolveDemoSpeciesAsync(dbContext, createdAtUtc, cancellationToken);
        var usersByUsername = await ResolveDemoUsersAsync(dbContext, createdAtUtc, cancellationToken);
        var clientsByDocument = await ResolveDemoClientsAsync(dbContext, createdAtUtc, cancellationToken);
        var petsByKey = await ResolveDemoPetsAsync(dbContext, clientsByDocument, speciesByDescription, createdAtUtc, cancellationToken);
        await ResolveDemoAppointmentsAsync(dbContext, usersByUsername, clientsByDocument, petsByKey, createdAtUtc, cancellationToken);
    }

    private async Task SeedExpandedDemoDataOnceAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        var createdAtUtc = DateTime.UtcNow;

        var speciesByDescription = await LoadSpeciesByDescriptionAsync(dbContext, cancellationToken);
        var breedsByKey = await ResolveExpandedBreedsAsync(dbContext, speciesByDescription, createdAtUtc, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var productTypesByDescription = await ResolveExpandedProductTypesAsync(dbContext, createdAtUtc, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var suppliersByName = await ResolveExpandedSuppliersAsync(dbContext, createdAtUtc, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var productsByDescription = await ResolveExpandedProductsAsync(
            dbContext,
            productTypesByDescription,
            suppliersByName,
            createdAtUtc,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var clientsByDocument = await LoadClientsByDocumentAsync(dbContext, cancellationToken);
        var petsByKey = await LoadPetsByKeyAsync(dbContext, cancellationToken);
        var usersByUsername = await LoadUsersByUsernameAsync(dbContext, cancellationToken);
        var appointmentsByKey = await LoadAppointmentsByKeyAsync(dbContext, cancellationToken);

        ApplyExpandedPetBreeds(petsByKey, breedsByKey);
        await dbContext.SaveChangesAsync(cancellationToken);

        var consultationsByKey = await ResolveExpandedConsultationsAsync(
            dbContext,
            usersByUsername,
            petsByKey,
            appointmentsByKey,
            createdAtUtc,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await ResolveExpandedConsultationUsagesAsync(
            dbContext,
            consultationsByKey,
            productsByDescription,
            createdAtUtc,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await ResolveExpandedSalesAsync(
            dbContext,
            clientsByDocument,
            productsByDescription,
            createdAtUtc,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task<Dictionary<string, Species>> LoadSpeciesByDescriptionAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.Species
            .AsTracking()
            .ToDictionaryAsync(species => species.Description, StringComparer.OrdinalIgnoreCase, cancellationToken);

    private static async Task<Dictionary<string, Client>> LoadClientsByDocumentAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.Clients
            .AsTracking()
            .Where(client => client.DocumentNumber != null)
            .ToDictionaryAsync(client => client.DocumentNumber!, StringComparer.OrdinalIgnoreCase, cancellationToken);

    private static async Task<Dictionary<(string ClientDocumentNumber, string PetName), Pet>> LoadPetsByKeyAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        var pets = await dbContext.Pets
            .AsTracking()
            .Include(pet => pet.Client)
            .ToListAsync(cancellationToken);

        return pets
            .Where(pet => !string.IsNullOrWhiteSpace(pet.Client?.DocumentNumber))
            .ToDictionary(
                pet => (pet.Client!.DocumentNumber!, pet.Name),
                pet => pet,
                EqualityComparer<(string ClientDocumentNumber, string PetName)>.Default);
    }

    private static async Task<Dictionary<string, AppUser>> LoadUsersByUsernameAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.Users
            .AsTracking()
            .ToDictionaryAsync(user => user.Username, StringComparer.OrdinalIgnoreCase, cancellationToken);

    private static async Task<Dictionary<(string VeterinarianUsername, DateTime ScheduledAt), Appointment>> LoadAppointmentsByKeyAsync(VeterinaryDbContext dbContext, CancellationToken cancellationToken)
    {
        var appointments = await dbContext.Appointments
            .AsTracking()
            .Include(appointment => appointment.AssignedDoctor)
            .ToListAsync(cancellationToken);

        return appointments
            .Where(appointment => !string.IsNullOrWhiteSpace(appointment.AssignedDoctor?.Username))
            .ToDictionary(
                appointment => (appointment.AssignedDoctor!.Username, appointment.ScheduledAt),
                appointment => appointment,
                EqualityComparer<(string VeterinarianUsername, DateTime ScheduledAt)>.Default);
    }

    private static async Task<Dictionary<(int SpeciesId, string Description), Breed>> ResolveExpandedBreedsAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<string, Species> speciesByDescription,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var existingBreeds = await dbContext.Breeds.AsTracking().ToListAsync(cancellationToken);
        var breedsByKey = existingBreeds.ToDictionary(breed => (breed.SpeciesId, breed.Description));

        foreach (var seed in ExpandedDemoBreeds)
        {
            if (!speciesByDescription.TryGetValue(seed.SpeciesDescription, out var species))
            {
                continue;
            }

            var key = (species.Id, seed.Description);
            if (breedsByKey.ContainsKey(key))
            {
                continue;
            }

            var breed = new Breed
            {
                SpeciesId = species.Id,
                Description = seed.Description,
                IsActive = true,
                CreatedAtUtc = createdAtUtc
            };

            dbContext.Breeds.Add(breed);
            breedsByKey[key] = breed;
        }

        return breedsByKey;
    }

    private static async Task<Dictionary<string, ProductType>> ResolveExpandedProductTypesAsync(
        VeterinaryDbContext dbContext,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var existingTypes = await dbContext.ProductTypes.AsTracking().ToListAsync(cancellationToken);
        var productTypesByDescription = existingTypes.ToDictionary(type => type.Description, StringComparer.OrdinalIgnoreCase);

        foreach (var seed in ExpandedDemoProductTypes)
        {
            if (productTypesByDescription.ContainsKey(seed.Description))
            {
                continue;
            }

            var productType = new ProductType
            {
                Description = seed.Description,
                IsActive = true,
                CreatedAtUtc = createdAtUtc
            };

            dbContext.ProductTypes.Add(productType);
            productTypesByDescription[seed.Description] = productType;
        }

        return productTypesByDescription;
    }

    private static async Task<Dictionary<string, Supplier>> ResolveExpandedSuppliersAsync(
        VeterinaryDbContext dbContext,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var suppliersByName = new Dictionary<string, Supplier>(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in ExpandedDemoSuppliers)
        {
            var existingSuppliers = await dbContext.Suppliers
                .AsTracking()
                .Where(supplier => supplier.Name == seed.Name)
                .ToListAsync(cancellationToken);

            var matchingSupplier = existingSuppliers.FirstOrDefault(existing => MatchesExpandedSupplier(existing, seed));
            if (matchingSupplier is not null)
            {
                suppliersByName[seed.Name] = matchingSupplier;
                continue;
            }

            if (existingSuppliers.Count > 0)
            {
                continue;
            }

            var supplier = new Supplier
            {
                Name = seed.Name,
                Phone = seed.Phone,
                Email = seed.Email,
                Address = seed.Address,
                IsActive = true,
                CreatedAtUtc = createdAtUtc
            };

            dbContext.Suppliers.Add(supplier);
            suppliersByName[seed.Name] = supplier;
        }

        return suppliersByName;
    }

    private static async Task<Dictionary<string, Product>> ResolveExpandedProductsAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<string, ProductType> productTypesByDescription,
        IReadOnlyDictionary<string, Supplier> suppliersByName,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var productsByDescription = new Dictionary<string, Product>(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in ExpandedDemoProducts)
        {
            if (!productTypesByDescription.TryGetValue(seed.ProductTypeDescription, out var productType)
                || !suppliersByName.TryGetValue(seed.SupplierName, out var supplier))
            {
                continue;
            }

            var existingProducts = await dbContext.Products
                .AsTracking()
                .Where(product => product.Description == seed.Description)
                .ToListAsync(cancellationToken);

            var matchingProduct = existingProducts.FirstOrDefault(existing => MatchesExpandedProduct(existing, productType, supplier, seed));
            if (matchingProduct is not null)
            {
                productsByDescription[seed.Description] = matchingProduct;
                continue;
            }

            if (existingProducts.Count > 0)
            {
                continue;
            }

            var product = new Product
            {
                Description = seed.Description,
                ProductTypeId = productType.Id,
                ProductType = productType,
                SupplierId = supplier.Id,
                Supplier = supplier,
                CostPrice = seed.CostPrice,
                SalePrice = seed.SalePrice,
                CurrentStock = seed.CurrentStock,
                MinimumStock = seed.MinimumStock,
                IsActive = true,
                CreatedAtUtc = createdAtUtc
            };

            dbContext.Products.Add(product);
            productsByDescription[seed.Description] = product;
        }

        return productsByDescription;
    }

    private static void ApplyExpandedPetBreeds(
        IReadOnlyDictionary<(string ClientDocumentNumber, string PetName), Pet> petsByKey,
        IReadOnlyDictionary<(int SpeciesId, string Description), Breed> breedsByKey)
    {
        foreach (var seed in ExpandedDemoPetBreeds)
        {
            if (!petsByKey.TryGetValue((seed.ClientDocumentNumber, seed.PetName), out var pet)
                || !Species.TryResolveCanonicalId(seed.SpeciesDescription, out var speciesId)
                || !breedsByKey.TryGetValue((speciesId, seed.BreedDescription), out var breed))
            {
                continue;
            }

            if (pet.BreedId is null)
            {
                pet.BreedId = breed.Id;
                pet.LegacyBreed = breed.Description;
                continue;
            }

            if (pet.BreedId == breed.Id)
            {
                pet.LegacyBreed = breed.Description;
            }
        }
    }

    private static async Task<Dictionary<(string ClientDocumentNumber, string PetName, DateTime PerformedAt), Consultation>> ResolveExpandedConsultationsAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<string, AppUser> usersByUsername,
        IReadOnlyDictionary<(string ClientDocumentNumber, string PetName), Pet> petsByKey,
        IReadOnlyDictionary<(string VeterinarianUsername, DateTime ScheduledAt), Appointment> appointmentsByKey,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var consultationsByKey = new Dictionary<(string ClientDocumentNumber, string PetName, DateTime PerformedAt), Consultation>();

        foreach (var seed in ExpandedDemoConsultations)
        {
            if (!usersByUsername.TryGetValue(seed.VeterinarianUsername, out var veterinarian)
                || !petsByKey.TryGetValue((seed.ClientDocumentNumber, seed.PetName), out var pet))
            {
                continue;
            }

            var performedAt = ResolveRelativeDateTime(seed.DayOffset, seed.Hour);
            var key = (seed.ClientDocumentNumber, seed.PetName, performedAt);
            Appointment? appointment = null;
            if (seed.AppointmentReference is not null)
            {
                appointmentsByKey.TryGetValue(
                    (seed.AppointmentReference.VeterinarianUsername, ResolveRelativeDateTime(seed.AppointmentReference.DayOffset, seed.AppointmentReference.Hour)),
                    out appointment);
            }

            var existingConsultation = await dbContext.Consultations
                .AsTracking()
                .SingleOrDefaultAsync(
                    consultation => consultation.PetId == pet.Id
                        && consultation.VeterinarianUserId == veterinarian.Id
                        && consultation.PerformedAt == performedAt,
                    cancellationToken);

            if (existingConsultation is null)
            {
                var consultation = new Consultation
                {
                    PetId = pet.Id,
                    Pet = pet,
                    VeterinarianUserId = veterinarian.Id,
                    Veterinarian = veterinarian,
                    AppointmentId = appointment?.Id,
                    Appointment = appointment,
                    PerformedAt = performedAt,
                    Symptoms = seed.Symptoms,
                    Diagnosis = seed.Diagnosis,
                    Treatment = seed.Treatment,
                    Observations = seed.Observations,
                    Fee = seed.Fee,
                    CreatedAtUtc = createdAtUtc
                };

                dbContext.Consultations.Add(consultation);
                consultationsByKey[key] = consultation;
                continue;
            }

            if (MatchesExpandedConsultation(existingConsultation, veterinarian, appointment, seed))
            {
                consultationsByKey[key] = existingConsultation;
            }
        }

        return consultationsByKey;
    }

    private static async Task ResolveExpandedConsultationUsagesAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<(string ClientDocumentNumber, string PetName, DateTime PerformedAt), Consultation> consultationsByKey,
        IReadOnlyDictionary<string, Product> productsByDescription,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        foreach (var seed in ExpandedDemoConsultationUsages)
        {
            var consultationKey = (seed.ClientDocumentNumber, seed.PetName, ResolveRelativeDateTime(seed.DayOffset, seed.Hour));
            if (!consultationsByKey.TryGetValue(consultationKey, out var consultation)
                || !productsByDescription.TryGetValue(seed.ProductDescription, out var product))
            {
                continue;
            }

            var existingUsage = await dbContext.ConsultationProductUsages
                .AsTracking()
                .SingleOrDefaultAsync(
                    usage => usage.ConsultationId == consultation.Id && usage.ProductId == product.Id,
                    cancellationToken);

            if (existingUsage is null)
            {
                dbContext.ConsultationProductUsages.Add(new ConsultationProductUsage
                {
                    ConsultationId = consultation.Id,
                    Consultation = consultation,
                    ProductId = product.Id,
                    Product = product,
                    Quantity = seed.Quantity,
                    CreatedAtUtc = createdAtUtc
                });
                continue;
            }

            if (existingUsage.Quantity != seed.Quantity)
            {
                continue;
            }
        }
    }

    private static async Task ResolveExpandedSalesAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<string, Client> clientsByDocument,
        IReadOnlyDictionary<string, Product> productsByDescription,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        foreach (var seed in ExpandedDemoSales)
        {
            if (!clientsByDocument.TryGetValue(seed.ClientDocumentNumber, out var client))
            {
                continue;
            }

            var soldAt = ResolveRelativeDateTime(seed.DayOffset, seed.Hour);
            var existingSale = await dbContext.Sales
                .AsTracking()
                .Include(sale => sale.Lines)
                .SingleOrDefaultAsync(
                    sale => sale.ClientId == client.Id && sale.SoldAt == soldAt,
                    cancellationToken);

            var saleLines = BuildExpandedSaleLines(seed, productsByDescription, createdAtUtc);
            if (saleLines.Count != seed.Lines.Length)
            {
                continue;
            }

            if (existingSale is null)
            {
                var sale = new Sale
                {
                    ClientId = client.Id,
                    Client = client,
                    SoldAt = soldAt,
                    IsActive = true,
                    CreatedAtUtc = createdAtUtc
                };

                sale.ReplaceLines(saleLines);
                dbContext.Sales.Add(sale);
                continue;
            }

            if (MatchesExpandedSale(existingSale, saleLines))
            {
                continue;
            }
        }
    }

    private static List<SaleLine> BuildExpandedSaleLines(
        ExpandedDemoSaleSeed seed,
        IReadOnlyDictionary<string, Product> productsByDescription,
        DateTime createdAtUtc)
    {
        var saleLines = new List<SaleLine>();
        foreach (var lineSeed in seed.Lines)
        {
            if (!productsByDescription.TryGetValue(lineSeed.ProductDescription, out var product))
            {
                return [];
            }

            saleLines.Add(new SaleLine
            {
                ProductId = product.Id,
                Product = product,
                Quantity = lineSeed.Quantity,
                UnitPrice = product.SalePrice,
                CreatedAtUtc = createdAtUtc
            });
        }

        return saleLines;
    }

    private static DateTime ResolveRelativeDateTime(int dayOffset, int hour) =>
        DateTime.Today.AddDays(dayOffset).AddHours(hour);

    private static async Task<Dictionary<string, Species>> ResolveDemoSpeciesAsync(
        VeterinaryDbContext dbContext,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var speciesByDescription = new Dictionary<string, Species>(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in DemoSpecies)
        {
            var existingSpecies = await dbContext.Species.SingleOrDefaultAsync(
                species => species.Id == seed.Id || species.Description == seed.Description,
                cancellationToken);

            if (existingSpecies is null)
            {
                existingSpecies = new Species
                {
                    Id = seed.Id,
                    Description = seed.Description,
                    IsActive = true,
                    CreatedAtUtc = createdAtUtc
                };

                dbContext.Species.Add(existingSpecies);
            }

            speciesByDescription[seed.Description] = existingSpecies;
        }

        return speciesByDescription;
    }

    private async Task<Dictionary<string, AppUser>> ResolveDemoUsersAsync(
        VeterinaryDbContext dbContext,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var usersByUsername = new Dictionary<string, AppUser>(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in DemoUsers)
        {
            var existingUser = await dbContext.Users.SingleOrDefaultAsync(
                user => user.Username == seed.Username,
                cancellationToken);

            if (existingUser is null)
            {
                var user = BuildDemoUser(seed, createdAtUtc);
                dbContext.Users.Add(user);
                usersByUsername[seed.Username] = user;
                continue;
            }

            if (MatchesDemoUser(existingUser, seed))
            {
                usersByUsername[seed.Username] = existingUser;
            }
        }

        return usersByUsername;
    }

    private static async Task<Dictionary<string, Client>> ResolveDemoClientsAsync(
        VeterinaryDbContext dbContext,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var clientsByDocument = new Dictionary<string, Client>(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in DemoClients)
        {
            var existingClient = await dbContext.Clients.SingleOrDefaultAsync(
                client => client.DocumentNumber == seed.DocumentNumber,
                cancellationToken);

            if (existingClient is null)
            {
                var client = BuildDemoClient(seed, createdAtUtc);
                dbContext.Clients.Add(client);
                clientsByDocument[seed.DocumentNumber] = client;
                continue;
            }

            if (MatchesDemoClient(existingClient, seed))
            {
                clientsByDocument[seed.DocumentNumber] = existingClient;
            }
        }

        return clientsByDocument;
    }

    private static async Task<Dictionary<(string ClientDocumentNumber, string PetName), Pet>> ResolveDemoPetsAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<string, Client> clientsByDocument,
        IReadOnlyDictionary<string, Species> speciesByDescription,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var petsByKey = new Dictionary<(string ClientDocumentNumber, string PetName), Pet>();

        foreach (var seed in DemoPets)
        {
            if (!clientsByDocument.TryGetValue(seed.ClientDocumentNumber, out var client))
            {
                continue;
            }

            if (!speciesByDescription.TryGetValue(seed.Species, out var species))
            {
                continue;
            }

            var existingPet = await dbContext.Pets
                .Include(pet => pet.Client)
                .SingleOrDefaultAsync(
                    pet => pet.Name == seed.Name && pet.Client!.DocumentNumber == seed.ClientDocumentNumber,
                    cancellationToken);

            var key = (seed.ClientDocumentNumber, seed.Name);

            if (existingPet is null)
            {
                var pet = BuildDemoPet(seed, client, species, createdAtUtc);
                dbContext.Pets.Add(pet);
                petsByKey[key] = pet;
                continue;
            }

            if (MatchesDemoPet(existingPet, client, species, seed))
            {
                petsByKey[key] = existingPet;
            }
        }

        return petsByKey;
    }

    private static async Task ResolveDemoAppointmentsAsync(
        VeterinaryDbContext dbContext,
        IReadOnlyDictionary<string, AppUser> usersByUsername,
        IReadOnlyDictionary<string, Client> clientsByDocument,
        IReadOnlyDictionary<(string ClientDocumentNumber, string PetName), Pet> petsByKey,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        foreach (var seed in DemoAppointments)
        {
            if (!usersByUsername.TryGetValue(seed.VeterinarianUsername, out var doctor)
                || !clientsByDocument.TryGetValue(seed.ClientDocumentNumber, out var client))
            {
                continue;
            }

            var attendingPets = new List<Pet>();
            var missingDependency = false;
            foreach (var petName in seed.PetNames)
            {
                if (!petsByKey.TryGetValue((seed.ClientDocumentNumber, petName), out var pet))
                {
                    missingDependency = true;
                    break;
                }

                attendingPets.Add(pet);
            }

            if (missingDependency)
            {
                continue;
            }

            var scheduledAt = DateTime.Today.AddDays(seed.DayOffset).AddHours(seed.Hour);
            var existingAppointment = await dbContext.Appointments
                .Include(appointment => appointment.Client)
                .Include(appointment => appointment.AssignedDoctor)
                .Include(appointment => appointment.AttendingPets)
                    .ThenInclude(attendingPet => attendingPet.Pet)
                .SingleOrDefaultAsync(
                    appointment => appointment.ScheduledAt == scheduledAt
                        && appointment.AssignedDoctor != null
                        && appointment.AssignedDoctor.Username == seed.VeterinarianUsername,
                    cancellationToken);

            if (existingAppointment is null)
            {
                dbContext.Appointments.Add(BuildDemoAppointment(seed, doctor, client, attendingPets, createdAtUtc));
                continue;
            }

            if (!MatchesDemoAppointment(existingAppointment, seed, client, attendingPets))
            {
                continue;
            }
        }
    }

    private AppUser BuildDemoUser(DemoUserSeed seed, DateTime createdAtUtc) => new()
    {
        Username = seed.Username,
        DisplayName = seed.DisplayName,
        PasswordHash = passwordHasher.HashPassword(seed.Password),
        RoleId = (int)seed.Role,
        IsActive = true,
        CreatedAtUtc = createdAtUtc
    };

    private static Client BuildDemoClient(DemoClientSeed seed, DateTime createdAtUtc) => new()
    {
        FullName = seed.FullName,
        DocumentNumber = seed.DocumentNumber,
        Phone = seed.Phone,
        IsActive = true,
        CreatedAtUtc = createdAtUtc
    };

    private static Pet BuildDemoPet(DemoPetSeed seed, Client client, Species species, DateTime createdAtUtc) => new()
    {
        Name = seed.Name,
        SpeciesId = species.Id,
        LegacySpecies = species.Description,
        Sex = seed.Sex,
        Client = client,
        IsActive = true,
        CreatedAtUtc = createdAtUtc
    };

    private static Appointment BuildDemoAppointment(
        DemoAppointmentSeed seed,
        AppUser doctor,
        Client client,
        IReadOnlyCollection<Pet> pets,
        DateTime createdAtUtc) => new()
    {
        Client = client,
        AssignedDoctor = doctor,
        ScheduledAt = DateTime.Today.AddDays(seed.DayOffset).AddHours(seed.Hour),
        Motive = seed.Motive,
        Status = seed.Status,
        CreatedAtUtc = createdAtUtc,
        AttendingPets = pets
            .Select(pet => new AppointmentPet
            {
                Pet = pet
            })
            .ToList()
    };

    private static bool MatchesDemoUser(AppUser existingUser, DemoUserSeed seed) =>
        existingUser.DisplayName == seed.DisplayName
        && existingUser.RoleId == (int)seed.Role
        && existingUser.IsActive;

    private static bool MatchesDemoClient(Client existingClient, DemoClientSeed seed) =>
        existingClient.FullName == seed.FullName
        && existingClient.DocumentNumber == seed.DocumentNumber
        && existingClient.Phone == seed.Phone;

    private static bool MatchesDemoPet(Pet existingPet, Client client, Species species, DemoPetSeed seed) =>
        existingPet.ClientId == client.Id
        && existingPet.Name == seed.Name
        && existingPet.SpeciesId == species.Id
        && existingPet.Species == seed.Species
        && existingPet.Sex == seed.Sex;

    private static bool MatchesDemoAppointment(
        Appointment existingAppointment,
        DemoAppointmentSeed seed,
        Client client,
        IReadOnlyCollection<Pet> pets)
    {
        if (existingAppointment.ClientId != client.Id
            || existingAppointment.Motive != seed.Motive
            || existingAppointment.Status != seed.Status)
        {
            return false;
        }

        var existingPetIds = existingAppointment.AttendingPets
            .Select(attendingPet => attendingPet.PetId)
            .OrderBy(id => id)
            .ToArray();
        var expectedPetIds = pets
            .Select(pet => pet.Id)
            .OrderBy(id => id)
            .ToArray();

        return existingPetIds.SequenceEqual(expectedPetIds);
    }

    private static bool MatchesExpandedSupplier(Supplier existingSupplier, ExpandedDemoSupplierSeed seed) =>
        existingSupplier.Name == seed.Name
        && existingSupplier.Phone == seed.Phone
        && existingSupplier.Email == seed.Email
        && existingSupplier.Address == seed.Address
        && existingSupplier.IsActive;

    private static bool MatchesExpandedProduct(
        Product existingProduct,
        ProductType productType,
        Supplier supplier,
        ExpandedDemoProductSeed seed) =>
        existingProduct.Description == seed.Description
        && existingProduct.ProductTypeId == productType.Id
        && existingProduct.SupplierId == supplier.Id
        && existingProduct.CostPrice == seed.CostPrice
        && existingProduct.SalePrice == seed.SalePrice
        && existingProduct.CurrentStock == seed.CurrentStock
        && existingProduct.MinimumStock == seed.MinimumStock
        && existingProduct.IsActive;

    private static bool MatchesExpandedConsultation(
        Consultation existingConsultation,
        AppUser veterinarian,
        Appointment? appointment,
        ExpandedDemoConsultationSeed seed) =>
        existingConsultation.VeterinarianUserId == veterinarian.Id
        && existingConsultation.AppointmentId == appointment?.Id
        && existingConsultation.Symptoms == seed.Symptoms
        && existingConsultation.Diagnosis == seed.Diagnosis
        && existingConsultation.Treatment == seed.Treatment
        && existingConsultation.Observations == seed.Observations
        && existingConsultation.Fee == seed.Fee;

    private static bool MatchesExpandedSale(Sale existingSale, IReadOnlyCollection<SaleLine> expectedLines)
    {
        var actualLines = existingSale.Lines
            .OrderBy(line => line.ProductId)
            .ThenBy(line => line.Id)
            .ToArray();
        var orderedExpectedLines = expectedLines
            .OrderBy(line => line.ProductId)
            .ThenBy(line => line.Quantity)
            .ToArray();

        if (!existingSale.IsActive
            || actualLines.Length != orderedExpectedLines.Length
            || existingSale.TotalAmount != orderedExpectedLines.Sum(line => line.LineTotal))
        {
            return false;
        }

        for (var index = 0; index < actualLines.Length; index++)
        {
            if (actualLines[index].ProductId != orderedExpectedLines[index].ProductId
                || actualLines[index].Quantity != orderedExpectedLines[index].Quantity
                || actualLines[index].UnitPrice != orderedExpectedLines[index].UnitPrice
                || actualLines[index].LineTotal != orderedExpectedLines[index].LineTotal)
            {
                return false;
            }
        }

        return true;
    }

    private static string ObtenerDescripcionRol(RoleName roleName) => roleName switch
    {
        RoleName.Admin => "Administrador",
        RoleName.Receptionist => "Recepcionista",
        RoleName.Veterinarian => "Veterinario",
        RoleName.ReadOnly => "Solo lectura",
        _ => roleName.ToString()
    };

    private sealed record DemoUserSeed(string Username, string DisplayName, RoleName Role, string Password);

    private sealed record DemoClientSeed(string FullName, string DocumentNumber, string Phone);

    private sealed record DemoSpeciesSeed(int Id, string Description);

    private sealed record DemoPetSeed(string ClientDocumentNumber, string Name, string Species, PetSex Sex);

    private sealed record DemoAppointmentSeed(
        string VeterinarianUsername,
        string ClientDocumentNumber,
        string[] PetNames,
        int DayOffset,
        int Hour,
        string Motive,
        AppointmentStatus Status);

    private sealed record ExpandedDemoProductTypeSeed(string Description);

    private sealed record ExpandedDemoSupplierSeed(string Name, string? Phone, string? Email, string? Address);

    private sealed record ExpandedDemoProductSeed(
        string Description,
        string ProductTypeDescription,
        string SupplierName,
        decimal CostPrice,
        decimal SalePrice,
        int CurrentStock,
        int MinimumStock);

    private sealed record ExpandedDemoBreedSeed(string SpeciesDescription, string Description);

    private sealed record ExpandedDemoPetBreedSeed(string ClientDocumentNumber, string PetName, string SpeciesDescription, string BreedDescription);

    private sealed record DemoAppointmentReference(string VeterinarianUsername, int DayOffset, int Hour);

    private sealed record ExpandedDemoConsultationSeed(
        string ClientDocumentNumber,
        string PetName,
        string VeterinarianUsername,
        DemoAppointmentReference? AppointmentReference,
        int DayOffset,
        int Hour,
        string Symptoms,
        string? Diagnosis,
        string? Treatment,
        string? Observations,
        decimal Fee);

    private sealed record ExpandedDemoConsultationUsageSeed(
        string ClientDocumentNumber,
        string PetName,
        int DayOffset,
        int Hour,
        string ProductDescription,
        int Quantity);

    private sealed record ExpandedDemoSaleSeed(string ClientDocumentNumber, int DayOffset, int Hour, ExpandedDemoSaleLineSeed[] Lines);

    private sealed record ExpandedDemoSaleLineSeed(string ProductDescription, int Quantity);
}
