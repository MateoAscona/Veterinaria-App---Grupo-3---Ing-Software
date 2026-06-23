using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Appointments;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Sales;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Application.Users;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Consultations;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Sales;
using VeterinaryApp.Domain.Users;
using VeterinaryApp.Infrastructure;
using VeterinaryApp.Infrastructure.Appointments;
using VeterinaryApp.Infrastructure.Auth;
using VeterinaryApp.Infrastructure.Clients;
using VeterinaryApp.Infrastructure.Consultations;
using VeterinaryApp.Infrastructure.Persistence;
using VeterinaryApp.Infrastructure.Pets;
using VeterinaryApp.Infrastructure.Products;
using VeterinaryApp.Infrastructure.Sales;
using VeterinaryApp.Infrastructure.Users;

namespace VeterinaryApp.Infrastructure.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task SeedAsync_IsIdempotent_ForRolesAndAdminUser()
    {
        await using var dbContext = CreateContext();
        var seed = new SeedData(new Pbkdf2PasswordHasher());

        await seed.SeedAsync(dbContext);
        await seed.SeedAsync(dbContext);

        Assert.Equal(4, await dbContext.Roles.CountAsync());
        Assert.Equal(1, await dbContext.Users.CountAsync(user => user.Username == SeedData.AdminUsername));
    }

    [Fact]
    public async Task DatabaseInitializer_SeedsDemoData_ForBootstrapOnlyDatabase()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            var passwordHasher = new Pbkdf2PasswordHasher();
            var users = await verifyContext.Users.Include(user => user.Role).ToListAsync();

            Assert.Equal(4, await verifyContext.Roles.CountAsync());
            Assert.Equal(5, users.Count);
            Assert.Equal(3, await verifyContext.Clients.CountAsync());
            Assert.Equal(4, await verifyContext.Pets.CountAsync());
            Assert.Equal(3, await verifyContext.Appointments.CountAsync());
            Assert.Equal(3, await verifyContext.ProductTypes.CountAsync());
            Assert.Equal(2, await verifyContext.Suppliers.CountAsync());
            Assert.Equal(4, await verifyContext.Products.CountAsync());
            Assert.Equal(3, await verifyContext.Breeds.CountAsync());
            Assert.Equal(2, await verifyContext.Consultations.CountAsync());
            Assert.Equal(3, await verifyContext.ConsultationProductUsages.CountAsync());
            Assert.Equal(2, await verifyContext.Sales.CountAsync());
            Assert.Equal(3, await verifyContext.SaleLines.CountAsync());
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.ExpandedDemoSeedKey));

            var moraBreed = await verifyContext.Pets
                .Where(pet => pet.Name == "Mora")
                .Select(pet => pet.BreedLookup!.Description)
                .SingleAsync();
            Assert.Equal("Poodle", moraBreed);

            var admin = Assert.Single(users.Where(user => user.Username == SeedData.AdminUsername));
            Assert.True(admin.IsActive);
            Assert.True(passwordHasher.Verify(SeedData.AdminPassword, admin.PasswordHash));

            foreach (var username in new[]
                     {
                         SeedData.ReceptionDemoUsername,
                         SeedData.ReadOnlyDemoUsername,
                         SeedData.VeterinarianVegaUsername,
                         SeedData.VeterinarianLeeUsername
                     })
            {
                var demoUser = Assert.Single(users.Where(user => user.Username == username));
                Assert.True(demoUser.IsActive);
                Assert.True(passwordHasher.Verify(SeedData.DemoPassword, demoUser.PasswordHash));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_IsIdempotent_OnSecondStartup()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);

            Assert.Equal(4, await verifyContext.Roles.CountAsync());
            Assert.Equal(5, await verifyContext.Users.CountAsync());
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.AdminUsername));
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.ReceptionDemoUsername));
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.ReadOnlyDemoUsername));
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.VeterinarianVegaUsername));
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.VeterinarianLeeUsername));
            Assert.Equal(3, await verifyContext.Clients.CountAsync());
            Assert.Equal(4, await verifyContext.Pets.CountAsync());
            Assert.Equal(3, await verifyContext.Appointments.CountAsync());
            Assert.Equal(2, await verifyContext.Species.CountAsync());
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.ExpandedDemoSeedKey));
            Assert.Equal(3, await verifyContext.ProductTypes.CountAsync());
            Assert.Equal(2, await verifyContext.Suppliers.CountAsync());
            Assert.Equal(4, await verifyContext.Products.CountAsync());
            Assert.Equal(3, await verifyContext.Breeds.CountAsync());
            Assert.Equal(2, await verifyContext.Consultations.CountAsync());
            Assert.Equal(3, await verifyContext.ConsultationProductUsages.CountAsync());
            Assert.Equal(2, await verifyContext.Sales.CountAsync());
            Assert.Equal(3, await verifyContext.SaleLines.CountAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_BackfillsExpandedDemoSeed_Once_ForLegacyV1Database()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            await PrepareLegacyV1OnlyDemoDatabaseAsync(options);

            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            await AssertExpandedDemoSliceAsync(verifyContext);
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.ExpandedDemoSeedKey));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_DoesNotDuplicateExpandedDemoSeed_OnRerunAfterBackfill()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            await PrepareLegacyV1OnlyDemoDatabaseAsync(options);

            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            await AssertExpandedDemoSliceAsync(verifyContext);
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.ExpandedDemoSeedKey));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_BackfillsLegacyPetSpeciesAndBreeds()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";

        try
        {
            await CreateLegacyPetDatabaseAsync(
                connectionString,
                new LegacyPetRow("30111222", "Mora", "Dog", "Caniche"),
                new LegacyPetRow("30111222", "Iggy", "Iguana", "Green"));

            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            var pets = await verifyContext.Pets
                .Include(pet => pet.SpeciesLookup)
                .Include(pet => pet.BreedLookup)
                .OrderBy(pet => pet.Name)
                .ToListAsync();

            Assert.Equal(3, await verifyContext.Species.CountAsync());
            Assert.Equal(5, await verifyContext.Breeds.CountAsync());

            var iggy = Assert.Single(pets.Where(pet => pet.Name == "Iggy"));
            Assert.Equal("Iguana", iggy.Species);
            Assert.NotNull(iggy.SpeciesLookup);
            Assert.Equal("Iguana", iggy.SpeciesLookup!.Description);
            Assert.NotNull(iggy.BreedLookup);
            Assert.Equal("Green", iggy.BreedLookup!.Description);

            var mora = Assert.Single(pets.Where(pet => pet.Name == "Mora"));
            Assert.Equal(Species.DogDescription, mora.Species);
            Assert.Equal(Species.DogId, mora.SpeciesId);
            Assert.NotNull(mora.BreedId);
            Assert.Equal("Caniche", mora.BreedLookup?.Description);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_LeavesBlankLegacyBreedAsNull()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";

        try
        {
            await CreateLegacyPetDatabaseAsync(connectionString, new LegacyPetRow("30111222", "Luna", "Cat", "   "));

            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            var pet = await verifyContext.Pets.SingleAsync(model => model.Name == "Luna");

            Assert.Equal(Species.CatDescription, pet.Species);
            Assert.Equal(Species.CatId, pet.SpeciesId);
            Assert.Null(pet.BreedId);
            Assert.Null(pet.LegacyBreed);
            Assert.Equal(3, await verifyContext.Breeds.CountAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_IsIdempotent_OnSecondStartup_ForLegacyPetBackfill()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";

        try
        {
            await CreateLegacyPetDatabaseAsync(
                connectionString,
                new LegacyPetRow("30111222", "Mora", "Dog", "Caniche"),
                new LegacyPetRow("30111222", "Luna", "Cat", null));

            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            Assert.Equal(2, await verifyContext.Species.CountAsync());
            Assert.Equal(4, await verifyContext.Breeds.CountAsync());
            Assert.Equal(0, await CountPetsWithoutSpeciesIdAsync(verifyContext));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_CanonicalizesDogAndCatSpeciesDuringBackfill()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";

        try
        {
            await CreateLegacyPetDatabaseAsync(
                connectionString,
                new LegacyPetRow("30111222", "Mora", "Dog", null),
                new LegacyPetRow("30111222", "Luna", "Cat", null));

            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            var descriptions = await verifyContext.Species
                .OrderBy(species => species.Id)
                .Select(species => species.Description)
                .ToListAsync();
            var pets = await verifyContext.Pets.OrderBy(pet => pet.Name).ToListAsync();

            Assert.Equal([Species.DogDescription, Species.CatDescription], descriptions);
            Assert.Equal(Species.CatDescription, pets[0].Species);
            Assert.Equal(Species.DogDescription, pets[1].Species);
            Assert.DoesNotContain(descriptions, description => description == "Dog" || description == "Cat");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_SeedsDemoData_WhenManualBusinessDataExists_AndDatabaseWasNotSeeded()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                setupContext.Clients.Add(new Client { FullName = "Existing Client", DocumentNumber = "99887766", Phone = "555-9090" });
                await setupContext.SaveChangesAsync();
            }

            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            Assert.Equal(4, await verifyContext.Roles.CountAsync());
            Assert.Equal(5, await verifyContext.Users.CountAsync());
            Assert.Equal(4, await verifyContext.Clients.CountAsync());
            Assert.Equal(4, await verifyContext.Pets.CountAsync());
            Assert.Equal(3, await verifyContext.Appointments.CountAsync());
            Assert.Equal(
                "Existing Client",
                await verifyContext.Clients
                    .Where(client => client.DocumentNumber == "99887766")
                    .Select(client => client.FullName)
                    .SingleAsync());
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_SeedsAppointments_WithSameClientPets_AndValidClinicSlots()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            var appointments = await verifyContext.Appointments
                .Include(appointment => appointment.Client)
                .Include(appointment => appointment.AssignedDoctor)
                    .ThenInclude(doctor => doctor!.Role)
                .Include(appointment => appointment.AttendingPets)
                    .ThenInclude(attendingPet => attendingPet.Pet)
                .ToListAsync();

            Assert.Equal(3, appointments.Count);

            foreach (var appointment in appointments)
            {
                Assert.NotNull(appointment.Client);
                Assert.NotNull(appointment.AssignedDoctor);
                Assert.True(appointment.AssignedDoctor!.IsActive);
                Assert.Equal(RoleName.Veterinarian, appointment.AssignedDoctor.Role?.Name);
                Assert.NotEmpty(appointment.AttendingPets);
                Assert.All(appointment.AttendingPets, attendingPet => Assert.Equal(appointment.ClientId, attendingPet.Pet?.ClientId));

                var time = TimeOnly.FromDateTime(appointment.ScheduledAt);
                Assert.Equal(0, appointment.ScheduledAt.Minute);
                Assert.Equal(0, appointment.ScheduledAt.Second);
                Assert.Equal(0, appointment.ScheduledAt.Millisecond);
                Assert.True(time >= new TimeOnly(8, 0));
                Assert.True(time <= new TimeOnly(17, 0));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_SkipsConflictingManualRows_ButSeedsSafeDemoRecordsOnce()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                setupContext.Roles.AddRange(
                    new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" },
                    new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" });
                setupContext.Users.AddRange(
                    new AppUser
                    {
                        Username = SeedData.ReceptionDemoUsername,
                        DisplayName = "Manual Reception",
                        PasswordHash = "hash",
                        RoleId = (int)RoleName.Receptionist,
                        IsActive = true
                    },
                    new AppUser
                    {
                        Username = SeedData.VeterinarianVegaUsername,
                        DisplayName = "Manual Doctor",
                        PasswordHash = "hash",
                        RoleId = (int)RoleName.Veterinarian,
                        IsActive = true
                    });
                setupContext.Clients.Add(new Client
                {
                    FullName = "Existing Ana",
                    DocumentNumber = "30111222",
                    Phone = "555-9999",
                    IsActive = true
                });
                await setupContext.SaveChangesAsync();
            }

            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.ReceptionDemoUsername));
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.VeterinarianVegaUsername));
            Assert.Equal("Manual Reception", await verifyContext.Users.Where(user => user.Username == SeedData.ReceptionDemoUsername).Select(user => user.DisplayName).SingleAsync());
            Assert.Equal("Manual Doctor", await verifyContext.Users.Where(user => user.Username == SeedData.VeterinarianVegaUsername).Select(user => user.DisplayName).SingleAsync());
            Assert.Equal(1, await verifyContext.Clients.CountAsync(client => client.DocumentNumber == "30111222"));
            Assert.Equal("Existing Ana", await verifyContext.Clients.Where(client => client.DocumentNumber == "30111222").Select(client => client.FullName).SingleAsync());
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.ReadOnlyDemoUsername));
            Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Username == SeedData.VeterinarianLeeUsername));
            Assert.Equal(3, await verifyContext.Clients.CountAsync());
            Assert.Equal(2, await verifyContext.Pets.CountAsync());
            Assert.Equal(1, await verifyContext.Appointments.CountAsync());
            Assert.Equal(1, await verifyContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_DoesNotPersistMarker_WhenDemoTransactionFails()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);

            var failure = new InvalidOperationException("boom");
            await using (var failingContext = new VeterinaryDbContext(options))
            {
                var initializer = new DatabaseInitializer(
                    failingContext,
                    new SeedData(new Pbkdf2PasswordHasher(), (_, _) => Task.FromException(failure)));

                var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.InitializeAsync());
                Assert.Same(failure, exception);
            }

            await using (var verifyFailedContext = new VeterinaryDbContext(options))
            {
                Assert.Equal(0, await verifyFailedContext.SeedRuns.CountAsync());
                Assert.Equal(1, await verifyFailedContext.Users.CountAsync(user => user.Username == SeedData.AdminUsername));
                Assert.Equal(0, await verifyFailedContext.Users.CountAsync(user => user.Username == SeedData.ReceptionDemoUsername));
                Assert.Equal(0, await verifyFailedContext.Clients.CountAsync());
                Assert.Equal(0, await verifyFailedContext.Pets.CountAsync());
                Assert.Equal(0, await verifyFailedContext.Appointments.CountAsync());
            }

            await InitializeDatabaseAsync(options);

            await using (var verifyRecoveredContext = new VeterinaryDbContext(options))
            {
                Assert.Equal(1, await verifyRecoveredContext.SeedRuns.CountAsync(seedRun => seedRun.Key == SeedData.DemoSeedKey));
                Assert.Equal(5, await verifyRecoveredContext.Users.CountAsync());
                Assert.Equal(3, await verifyRecoveredContext.Clients.CountAsync());
                Assert.Equal(4, await verifyRecoveredContext.Pets.CountAsync());
                Assert.Equal(3, await verifyRecoveredContext.Appointments.CountAsync());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task SQLiteData_PersistsAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;
            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                await new SeedData(new Pbkdf2PasswordHasher()).SeedAsync(setupContext);
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var admin = await readContext.Users.Include(user => user.Role).SingleAsync(user => user.Username == SeedData.AdminUsername);
                Assert.Equal(RoleName.Admin, admin.Role?.Name);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task SearchAsync_OnlyUsesConfiguredClientAndPetFields()
    {
        await using var context = CreateContext();
        context.Clients.AddRange(
            new Client { FullName = "Ana Perez", DocumentNumber = "12345678", Phone = "555-1000", Email = "ana@test.com" },
            new Client { FullName = "Bruno Diaz", DocumentNumber = "87654321", Phone = "555-2000", Email = "bruno@test.com" });
        await context.SaveChangesAsync();

        context.Pets.AddRange(
            new Pet { Name = "Mora", Species = "Perro", Breed = "Caniche", ClientId = context.Clients.Single(client => client.FullName == "Ana Perez").Id },
            new Pet { Name = "Luna", Species = "Gato", Breed = "Siames", ClientId = context.Clients.Single(client => client.FullName == "Bruno Diaz").Id });
        await context.SaveChangesAsync();

        var clientRepository = new ClientRepository(context);
        var petRepository = new PetRepository(context);

        Assert.Single(await clientRepository.SearchAsync("Ana"));
        Assert.Single(await clientRepository.SearchAsync("12345678"));
        Assert.Empty(await clientRepository.SearchAsync("555-1000"));
        Assert.Empty(await clientRepository.SearchAsync("ana@test.com"));

        Assert.Single(await petRepository.SearchAsync("Mora"));
        Assert.Single(await petRepository.SearchAsync("Ana"));
        Assert.Single(await petRepository.SearchAsync("Perro"));
        Assert.Single(await petRepository.SearchAsync("Caniche"));
    }

    [Fact]
    public async Task ClientAndPetRepositories_PersistAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;
            int clientId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var clientRepository = new ClientRepository(setupContext);
                var petRepository = new PetRepository(setupContext);
                var client = new Client { FullName = "Ada Lovelace", Phone = "555" };
                await clientRepository.SaveAsync(client);
                clientId = client.Id;
                await petRepository.SaveAsync(new Pet { Name = "Mora", Species = "Dog", ClientId = clientId, Sex = PetSex.Female });
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var pets = await new PetRepository(readContext).SearchAsync("Mora");
                Assert.Single(pets);
                Assert.Equal("Ada Lovelace", pets[0].Client?.FullName);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task UserRepository_SearchAsync_FiltersByUsernameAndDisplayName_WithRolesLoaded()
    {
        await using var context = CreateContext();
        context.Roles.AddRange(
            new Role { Id = (int)RoleName.Admin, Name = RoleName.Admin, Description = "Admin" },
            new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" },
            new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" });
        context.Users.AddRange(
            new AppUser { Username = "julia.g", DisplayName = "Julia Garcia", PasswordHash = "hash", RoleId = (int)RoleName.Receptionist, IsActive = true },
            new AppUser { Username = "vet.rojas", DisplayName = "Dr. Rojas", PasswordHash = "hash", RoleId = (int)RoleName.Veterinarian, IsActive = true },
            new AppUser { Username = "admin", DisplayName = "Administrador", PasswordHash = "hash", RoleId = (int)RoleName.Admin, IsActive = true });
        await context.SaveChangesAsync();

        var repository = new UserRepository(context);

        var byUsername = await repository.SearchAsync("vet.");
        var byDisplayName = await repository.SearchAsync("Julia");

        var veterinarian = Assert.Single(byUsername);
        Assert.Equal("vet.rojas", veterinarian.Username);
        Assert.Equal(RoleName.Veterinarian, veterinarian.Role?.Name);

        var receptionist = Assert.Single(byDisplayName);
        Assert.Equal("julia.g", receptionist.Username);
        Assert.Equal(RoleName.Receptionist, receptionist.Role?.Name);
    }

    [Fact]
    public async Task UserRepository_ListRolesAsync_ReturnsExistingRolesOrderedById()
    {
        await using var context = CreateContext();
        context.Roles.AddRange(
            new Role { Id = (int)RoleName.ReadOnly, Name = RoleName.ReadOnly, Description = "Read only" },
            new Role { Id = (int)RoleName.Admin, Name = RoleName.Admin, Description = "Admin" },
            new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" },
            new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" });
        await context.SaveChangesAsync();

        var repository = new UserRepository(context);

        var roles = await repository.ListRolesAsync();

        Assert.Equal(
            [(int)RoleName.Admin, (int)RoleName.Receptionist, (int)RoleName.Veterinarian, (int)RoleName.ReadOnly],
            roles.Select(role => role.Id).ToArray());
    }

    [Fact]
    public async Task UserRepository_SaveAsync_CreatesAndUpdatesUserPersistence()
    {
        await using var context = CreateContext();
        context.Roles.AddRange(
            new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" },
            new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" });
        await context.SaveChangesAsync();

        var repository = new UserRepository(context);
        var createdAtUtc = new DateTime(2026, 6, 19, 0, 0, 0, DateTimeKind.Utc);
        var user = new AppUser
        {
            Username = "julia",
            DisplayName = "Julia Alvarez",
            PasswordHash = "hash:create",
            RoleId = (int)RoleName.Receptionist,
            Role = new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Detached role" },
            IsActive = true,
            CreatedAtUtc = createdAtUtc
        };

        await repository.SaveAsync(user);

        Assert.True(user.Id > 0);
        var created = await repository.GetByIdAsync(user.Id);
        Assert.NotNull(created);
        Assert.Equal("Julia Alvarez", created!.DisplayName);
        Assert.Equal(RoleName.Receptionist, created.Role?.Name);
        Assert.Equal(createdAtUtc, created.CreatedAtUtc);

        created.Username = "j.alvarez";
        created.DisplayName = "Julia Actualizada";
        created.PasswordHash = "hash:update";
        created.RoleId = (int)RoleName.Veterinarian;
        created.Role = new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Detached role" };
        created.IsActive = false;

        await repository.SaveAsync(created);
        context.ChangeTracker.Clear();

        var updated = await repository.GetByIdAsync(user.Id);
        Assert.NotNull(updated);
        Assert.Equal("j.alvarez", updated!.Username);
        Assert.Equal("Julia Actualizada", updated.DisplayName);
        Assert.Equal("hash:update", updated.PasswordHash);
        Assert.Equal(RoleName.Veterinarian, updated.Role?.Name);
        Assert.False(updated.IsActive);
        Assert.Equal(createdAtUtc, updated.CreatedAtUtc);
    }

    [Fact]
    public async Task UserRepository_SaveAsync_ThrowsOnDuplicateUsername()
    {
        await using var context = CreateContext();
        context.Roles.Add(new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" });
        await context.SaveChangesAsync();

        var repository = new UserRepository(context);
        await repository.SaveAsync(new AppUser
        {
            Username = "maria",
            DisplayName = "Maria",
            PasswordHash = "hash:one",
            RoleId = (int)RoleName.Receptionist,
            IsActive = true
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveAsync(new AppUser
        {
            Username = "maria",
            DisplayName = "Otra Maria",
            PasswordHash = "hash:two",
            RoleId = (int)RoleName.Receptionist,
            IsActive = true
        }));
    }

    [Fact]
    public async Task UserRepository_GetActiveVeterinariansAsync_ExcludesDeactivatedOrReassignedUsers()
    {
        await using var context = CreateContext();
        context.Roles.AddRange(
            new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" },
            new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" });
        context.Users.AddRange(
            new AppUser { Username = "vet.active", DisplayName = "Dr. Active", PasswordHash = "hash", RoleId = (int)RoleName.Veterinarian, IsActive = true },
            new AppUser { Username = "vet.reassign", DisplayName = "Dr. Reassign", PasswordHash = "hash", RoleId = (int)RoleName.Veterinarian, IsActive = true });
        await context.SaveChangesAsync();

        var repository = new UserRepository(context);
        var seeded = await repository.GetActiveVeterinariansAsync();
        Assert.Equal(2, seeded.Count);

        var deactivated = await repository.GetByIdAsync(seeded.Single(user => user.Username == "vet.active").Id);
        var reassigned = await repository.GetByIdAsync(seeded.Single(user => user.Username == "vet.reassign").Id);
        Assert.NotNull(deactivated);
        Assert.NotNull(reassigned);

        deactivated!.IsActive = false;
        await repository.SaveAsync(deactivated);

        reassigned!.RoleId = (int)RoleName.Receptionist;
        reassigned.Role = new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Detached role" };
        await repository.SaveAsync(reassigned);
        context.ChangeTracker.Clear();

        var remaining = await repository.GetActiveVeterinariansAsync();
        Assert.Empty(remaining);
    }

    [Fact]
    public async Task AppointmentRepository_SearchesByClientMotiveAndDoctor()
    {
        await using var context = CreateContext();
        var veterinarianRole = new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" };
        var receptionistRole = new Role { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" };
        context.Roles.AddRange(veterinarianRole, receptionistRole);
        context.Users.AddRange(
            new AppUser { Username = "dr.vega", DisplayName = "Dr. Vega", PasswordHash = "hash", RoleId = veterinarianRole.Id },
            new AppUser { Username = "frontdesk", DisplayName = "Front Desk", PasswordHash = "hash", RoleId = receptionistRole.Id });
        context.Clients.AddRange(
            new Client { FullName = "Ana Perez" },
            new Client { FullName = "Bruno Diaz" });
        await context.SaveChangesAsync();

        var doctor = await context.Users.SingleAsync(user => user.Username == "dr.vega");
        var ana = await context.Clients.SingleAsync(client => client.FullName == "Ana Perez");
        var bruno = await context.Clients.SingleAsync(client => client.FullName == "Bruno Diaz");
        var repository = new AppointmentRepository(context);

        await repository.SaveAsync(new Appointment
        {
            ClientId = ana.Id,
            ScheduledAt = new DateTime(2026, 6, 20, 10, 0, 0),
            Motive = "Annual vaccine",
            AssignedDoctorUserId = doctor.Id,
            Status = AppointmentStatus.Scheduled
        });

        await repository.SaveAsync(new Appointment
        {
            ClientId = bruno.Id,
            ScheduledAt = new DateTime(2026, 6, 21, 11, 0, 0),
            Motive = "Grooming",
            AssignedDoctorUserId = doctor.Id,
            Status = AppointmentStatus.Scheduled
        });

        Assert.Single(await repository.SearchAsync("Ana"));
        Assert.Single(await repository.SearchAsync("vaccine"));

        var byDoctor = await repository.SearchAsync("Vega");
        Assert.Equal(2, byDoctor.Count);
        Assert.Equal("Ana Perez", byDoctor[0].Client?.FullName);
        Assert.Equal("Dr. Vega", byDoctor[0].AssignedDoctor?.DisplayName);
    }

    [Fact]
    public async Task AppointmentRepository_GetBookedSlotsAndExistsConflict_ExcludeCurrentAppointment()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.vega", "Dr. Vega");
        var otherDoctor = await SeedVeterinarianAsync(context, "dr.lee", "Dr. Lee");
        var client = await SeedClientAsync(context, "Ada Lovelace");
        var repository = new AppointmentRepository(context);

        await repository.SaveAsync(new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 22, 8, 0, 0),
            Motive = "First",
            Status = AppointmentStatus.Scheduled
        });

        await repository.SaveAsync(new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 22, 10, 0, 0),
            Motive = "Canceled",
            Status = AppointmentStatus.Canceled
        });

        var editable = new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 22, 11, 0, 0),
            Motive = "Editable",
            Status = AppointmentStatus.Scheduled
        };
        await repository.SaveAsync(editable);

        await repository.SaveAsync(new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = otherDoctor.Id,
            ScheduledAt = new DateTime(2026, 6, 22, 9, 0, 0),
            Motive = "Other doctor",
            Status = AppointmentStatus.Scheduled
        });

        var bookedSlots = await repository.GetBookedSlotsAsync(doctor.Id, new DateOnly(2026, 6, 22), editable.Id);

        Assert.Single(bookedSlots);
        Assert.Equal(new DateTime(2026, 6, 22, 8, 0, 0), bookedSlots[0]);
        Assert.True(await repository.ExistsConflictAsync(doctor.Id, new DateTime(2026, 6, 22, 8, 0, 0), null));
        Assert.False(await repository.ExistsConflictAsync(doctor.Id, new DateTime(2026, 6, 22, 11, 0, 0), editable.Id));
    }

    [Fact]
    public async Task AppointmentRepository_GetConsultationCandidates_FiltersByPetAndStatus_WithHydration()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.vega", "Dr. Vega");
        var client = await SeedClientAsync(context, "Ada Lovelace");
        context.Pets.AddRange(
            new Pet { Name = "Mora", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female },
            new Pet { Name = "Luna", Species = "Cat", ClientId = client.Id, Sex = PetSex.Female });
        await context.SaveChangesAsync();

        var mora = await context.Pets.SingleAsync(pet => pet.Name == "Mora");
        var luna = await context.Pets.SingleAsync(pet => pet.Name == "Luna");
        var repository = new AppointmentRepository(context);

        await repository.SaveAsync(new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 23, 8, 0, 0),
            Motive = "Allowed",
            Status = AppointmentStatus.Completed,
            AttendingPets = [new AppointmentPet { PetId = mora.Id }]
        });

        await repository.SaveAsync(new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 23, 9, 0, 0),
            Motive = "Wrong status",
            Status = AppointmentStatus.Canceled,
            AttendingPets = [new AppointmentPet { PetId = mora.Id }]
        });

        await repository.SaveAsync(new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 23, 10, 0, 0),
            Motive = "Wrong pet",
            Status = AppointmentStatus.Scheduled,
            AttendingPets = [new AppointmentPet { PetId = luna.Id }]
        });

        var candidates = await repository.GetConsultationCandidatesAsync(mora.Id);

        var candidate = Assert.Single(candidates);
        Assert.Equal("Allowed", candidate.Motive);
        Assert.Equal(AppointmentStatus.Completed, candidate.Status);
        Assert.Equal("Ada Lovelace", candidate.Client?.FullName);
        Assert.Equal("Dr. Vega", candidate.AssignedDoctor?.DisplayName);
        Assert.Contains(candidate.AttendingPets, attendingPet => attendingPet.Pet?.Name == "Mora");
    }

    [Fact]
    public async Task AppointmentRepository_SaveAsync_ThrowsClearConflictForDuplicateVeterinarianSchedule()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.vega", "Dr. Vega");
        var clientA = await SeedClientAsync(context, "Ada Lovelace");
        var clientB = await SeedClientAsync(context, "Grace Hopper");
        var repository = new AppointmentRepository(context);

        await repository.SaveAsync(new Appointment
        {
            ClientId = clientA.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 22, 10, 0, 0),
            Motive = "Existing",
            Status = AppointmentStatus.Scheduled
        });

        var exception = await Assert.ThrowsAsync<AppointmentConflictException>(() => repository.SaveAsync(new Appointment
        {
            ClientId = clientB.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 22, 10, 0, 0),
            Motive = "Collision",
            Status = AppointmentStatus.Scheduled
        }));

        Assert.Contains("veterinarian", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Pet_Save_FailsWithoutExistingClient()
    {
        await using var dbContext = CreateContext();
        dbContext.Pets.Add(new Pet { Name = "Mora", Species = "Dog", ClientId = 999 });

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task DatabaseInitializer_CreatesAppointmentSchemaIdempotently_WithoutConsultationLinkSetup()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;
            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.OpenConnectionAsync();
                await setupContext.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS \"Legacy\" (\"Id\" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT);");
            }

            await using (var initContext = new VeterinaryDbContext(options))
            {
                var initializer = new DatabaseInitializer(initContext, new SeedData(new Pbkdf2PasswordHasher()));
                await initializer.InitializeAsync();
                await initializer.InitializeAsync();
            }

            await using (var verifyContext = new VeterinaryDbContext(options))
            {
                var appointmentLinkTableCount = await CountTablesAsync(verifyContext, "AppointmentConsultationLinks");
                Assert.Equal(0, appointmentLinkTableCount);

                var veterinarianRole = await verifyContext.Roles.SingleAsync(role => role.Name == RoleName.Veterinarian);
                verifyContext.Users.Add(new AppUser
                {
                    Username = "dr.init",
                    DisplayName = "Dr. Init",
                    PasswordHash = "hash",
                    RoleId = veterinarianRole.Id,
                    IsActive = true
                });
                await verifyContext.SaveChangesAsync();

                await new ClientRepository(verifyContext).SaveAsync(new Client { FullName = "Grace Hopper" });
                var client = await verifyContext.Clients.SingleAsync(model => model.FullName == "Grace Hopper");

                verifyContext.Pets.Add(new Pet { Name = "Compiler", Species = "Cat", ClientId = client.Id, Sex = PetSex.Female });
                await verifyContext.SaveChangesAsync();

                var veterinarian = verifyContext.Users.Include(user => user.Role).First(user => user.Username == "dr.init");
                var pet = await verifyContext.Pets.SingleAsync(model => model.Name == "Compiler");
                var appointmentRepository = new AppointmentRepository(verifyContext);

                await appointmentRepository.SaveAsync(new Appointment
                {
                    ClientId = client.Id,
                    AssignedDoctorUserId = veterinarian.Id,
                    ScheduledAt = new DateTime(2026, 6, 22, 9, 0, 0),
                    Motive = "Post-op check",
                    Status = AppointmentStatus.Scheduled,
                    AttendingPets = [new AppointmentPet { PetId = pet.Id }]
                });

                var appointmentId = await verifyContext.Appointments
                    .Where(model => model.Motive == "Post-op check")
                    .Select(model => model.Id)
                    .SingleAsync();
                var appointment = await appointmentRepository.GetByIdAsync(appointmentId);
                Assert.NotNull(appointment);
                Assert.Single(appointment!.AttendingPets);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_CreatesConsultationSchemaIdempotently_WithIndexes_AndNullableAppointmentId()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;

            await using (var initContext = new VeterinaryDbContext(options))
            {
                var initializer = new DatabaseInitializer(initContext, new SeedData(new Pbkdf2PasswordHasher()));
                await initializer.InitializeAsync();
                await initializer.InitializeAsync();
            }

            await using (var verifyContext = new VeterinaryDbContext(options))
            {
                Assert.Equal(1, await CountTablesAsync(verifyContext, "Consultations"));
                Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Consultations_PetId"));
                Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Consultations_VeterinarianUserId"));
                Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Consultations_AppointmentId"));
                Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Consultations_PerformedAt"));

                var pet = await verifyContext.Pets.Include(model => model.Client).FirstAsync();
                var veterinarian = await verifyContext.Users.Include(model => model.Role).SingleAsync(model => model.Username == SeedData.VeterinarianVegaUsername);
                var repository = new ConsultationRepository(verifyContext);

                await repository.SaveAsync(new Consultation
                {
                    PetId = pet.Id,
                    Pet = pet,
                    AppointmentId = null,
                    VeterinarianUserId = veterinarian.Id,
                    Veterinarian = veterinarian,
                    PerformedAt = new DateTime(2026, 6, 26, 9, 30, 0),
                    Symptoms = "Walk-in check",
                    Fee = 75m
                });

                var saved = await verifyContext.Consultations.SingleAsync(model => model.Symptoms == "Walk-in check");
                Assert.Null(saved.AppointmentId);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task AppointmentRepository_PersistsAggregateWithoutConsultationDataAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;
            int appointmentId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var veterinarianRole = new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" };
                setupContext.Roles.Add(veterinarianRole);
                setupContext.Users.Add(new AppUser { Username = "dr.liu", DisplayName = "Dr. Liu", PasswordHash = "hash", RoleId = veterinarianRole.Id });
                setupContext.Clients.Add(new Client { FullName = "Ada Lovelace" });
                await setupContext.SaveChangesAsync();

                var client = await setupContext.Clients.SingleAsync();
                var doctor = await setupContext.Users.SingleAsync();
                setupContext.Pets.AddRange(
                    new Pet { Name = "Mora", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female },
                    new Pet { Name = "Luna", Species = "Cat", ClientId = client.Id, Sex = PetSex.Female });
                await setupContext.SaveChangesAsync();

                var pets = await setupContext.Pets.OrderBy(pet => pet.Name).ToListAsync();
                var repository = new AppointmentRepository(setupContext);
                var appointment = new Appointment
                {
                    ClientId = client.Id,
                    ScheduledAt = new DateTime(2026, 6, 25, 15, 0, 0),
                    Motive = "Follow-up",
                    AssignedDoctorUserId = doctor.Id,
                    Status = AppointmentStatus.Completed,
                    AttendingPets = pets.Select(pet => new AppointmentPet { PetId = pet.Id }).ToList()
                };

                await repository.SaveAsync(appointment);
                appointmentId = appointment.Id;
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var appointment = await new AppointmentRepository(readContext).GetByIdAsync(appointmentId);
                Assert.NotNull(appointment);
                Assert.Equal("Ada Lovelace", appointment!.Client?.FullName);
                Assert.Equal("Dr. Liu", appointment.AssignedDoctor?.DisplayName);
                Assert.Equal(2, appointment.AttendingPets.Count);
                Assert.Contains(appointment.AttendingPets, attendingPet => attendingPet.Pet?.Name == "Mora");
                Assert.Contains(appointment.AttendingPets, attendingPet => attendingPet.Pet?.Name == "Luna");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_CreatesConsultationProductUsageSchemaIdempotently_WithIndexes()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);

            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            Assert.Equal(1, await CountTablesAsync(verifyContext, "ConsultationProductUsages"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_ConsultationProductUsages_ConsultationId"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_ConsultationProductUsages_ProductId"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_ConsultationProductUsages_ConsultationId_ProductId"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task ConsultationRepository_AllowsManyConsultationsPerAppointment()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.lee", "Dr. Lee");
        var client = await SeedClientAsync(context, "Grace Hopper");
        context.Pets.Add(new Pet { Name = "Compiler", Species = "Cat", ClientId = client.Id, Sex = PetSex.Female });
        await context.SaveChangesAsync();

        var pet = await context.Pets.Include(model => model.Client).SingleAsync(model => model.Name == "Compiler");
        var appointmentRepository = new AppointmentRepository(context);
        var consultationRepository = new ConsultationRepository(context);

        var appointment = new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 27, 10, 0, 0),
            Motive = "Shared origin",
            Status = AppointmentStatus.Completed,
            AttendingPets = [new AppointmentPet { PetId = pet.Id }]
        };
        await appointmentRepository.SaveAsync(appointment);

        await consultationRepository.SaveAsync(new Consultation
        {
            PetId = pet.Id,
            Pet = pet,
            AppointmentId = appointment.Id,
            Appointment = appointment,
            VeterinarianUserId = doctor.Id,
            Veterinarian = doctor,
            PerformedAt = new DateTime(2026, 6, 27, 10, 30, 0),
            Symptoms = "Initial exam",
            Fee = 100m
        });

        await consultationRepository.SaveAsync(new Consultation
        {
            PetId = pet.Id,
            Pet = pet,
            AppointmentId = appointment.Id,
            Appointment = appointment,
            VeterinarianUserId = doctor.Id,
            Veterinarian = doctor,
            PerformedAt = new DateTime(2026, 6, 27, 11, 0, 0),
            Symptoms = "Follow-up notes",
            Fee = 40m
        });

        var linkedConsultations = await context.Consultations.Where(model => model.AppointmentId == appointment.Id).ToListAsync();
        Assert.Equal(2, linkedConsultations.Count);
    }

    [Fact]
    public async Task ConsultationService_SaveAsync_PersistsConsultationByForeignKeys_WhenAppointmentDoctorMatchesVeterinarian()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.same", "Dr. Same");
        var client = await SeedClientAsync(context, "Katherine Johnson");
        context.Pets.Add(new Pet { Name = "Orbit", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female });
        await context.SaveChangesAsync();

        var pet = await context.Pets.SingleAsync(model => model.Name == "Orbit");
        var appointmentRepository = new AppointmentRepository(context);
        var appointment = new Appointment
        {
            ClientId = client.Id,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 29, 15, 0, 0),
            Motive = "Dermatology review",
            Status = AppointmentStatus.Completed,
            AttendingPets = [new AppointmentPet { PetId = pet.Id }]
        };
        await appointmentRepository.SaveAsync(appointment);

        var service = new ConsultationService(
            new ConsultationRepository(context),
            appointmentRepository,
            new PetRepository(context),
            new ProductRepository(context),
            new UserRepository(context),
            SignedIn("Veterinarian"),
            new PermissionService());

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            pet.Id,
            appointment.Id,
            doctor.Id,
            new DateTime(2026, 6, 29, 15, 30, 0),
            "Itchy skin",
            "Dermatitis",
            "Medicated bath",
            null,
            95m,
            []));

        Assert.True(result.Succeeded);

        var saved = await new ConsultationRepository(context).GetByIdAsync(result.Value);
        Assert.NotNull(saved);
        Assert.Equal(pet.Id, saved!.PetId);
        Assert.Equal(appointment.Id, saved.AppointmentId);
        Assert.Equal(doctor.Id, saved.VeterinarianUserId);
        Assert.Equal("Dr. Same", saved.Veterinarian?.DisplayName);
        Assert.Equal("Dermatology review", saved.Appointment?.Motive);
    }

    [Fact]
    public async Task ConsultationService_SaveAsync_AllowsMultipleProductsSharingSupplier()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.shared", "Dr. Shared");
        var client = await SeedClientAsync(context, "Margaret Hamilton");
        context.Pets.Add(new Pet { Name = "Pixel", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female });

        var sharedType = new ProductType { Description = "Shared type" };
        var sharedSupplier = new Supplier { Name = "Shared supplier" };
        context.ProductTypes.Add(sharedType);
        context.Suppliers.Add(sharedSupplier);
        await context.SaveChangesAsync();

        context.Products.AddRange(
            new Product
            {
                Description = "Bandage",
                ProductTypeId = sharedType.Id,
                SupplierId = sharedSupplier.Id,
                CostPrice = 1m,
                SalePrice = 2m,
                CurrentStock = 10,
                MinimumStock = 0
            },
            new Product
            {
                Description = "Syringe",
                ProductTypeId = sharedType.Id,
                SupplierId = sharedSupplier.Id,
                CostPrice = 1m,
                SalePrice = 2m,
                CurrentStock = 10,
                MinimumStock = 0
            });
        await context.SaveChangesAsync();

        var pet = await context.Pets.SingleAsync(model => model.Name == "Pixel");
        var products = await context.Products.OrderBy(product => product.Id).ToListAsync();

        var service = new ConsultationService(
            new ConsultationRepository(context),
            new AppointmentRepository(context),
            new PetRepository(context),
            new ProductRepository(context),
            new UserRepository(context),
            SignedIn("Veterinarian"),
            new PermissionService());

        var result = await service.SaveAsync(new SaveConsultationRequest(
            null,
            pet.Id,
            null,
            doctor.Id,
            new DateTime(2026, 6, 29, 16, 0, 0),
            "Post-op care",
            null,
            null,
            null,
            120m,
            [
                new SaveConsultationProductUsage(products[0].Id, 1),
                new SaveConsultationProductUsage(products[1].Id, 1)
            ]));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task ConsultationRepository_ReloadsAndSearchesWithHydratedRelationsAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;
            int consultationId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var doctor = await SeedVeterinarianAsync(setupContext, "dr.house", "Dr. House");
                var client = await SeedClientAsync(setupContext, "Ada Lovelace");
                setupContext.Pets.Add(new Pet { Name = "Mora", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female });
                await setupContext.SaveChangesAsync();

                var pet = await setupContext.Pets.Include(model => model.Client).SingleAsync(model => model.Name == "Mora");
                var appointmentRepository = new AppointmentRepository(setupContext);
                var consultationRepository = new ConsultationRepository(setupContext);

                var appointment = new Appointment
                {
                    ClientId = client.Id,
                    AssignedDoctorUserId = doctor.Id,
                    ScheduledAt = new DateTime(2026, 6, 28, 14, 0, 0),
                    Motive = "Dental review",
                    Status = AppointmentStatus.Completed,
                    AttendingPets = [new AppointmentPet { PetId = pet.Id }]
                };
                await appointmentRepository.SaveAsync(appointment);

                var consultation = new Consultation
                {
                    PetId = pet.Id,
                    Pet = pet,
                    AppointmentId = appointment.Id,
                    Appointment = appointment,
                    VeterinarianUserId = doctor.Id,
                    Veterinarian = doctor,
                    PerformedAt = new DateTime(2026, 6, 28, 14, 45, 0),
                    Symptoms = "Dental tartar",
                    Diagnosis = "Gingivitis",
                    Treatment = "Cleaning",
                    Observations = "Needs control",
                    Fee = 120m
                };

                await consultationRepository.SaveAsync(consultation);
                consultationId = consultation.Id;
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var repository = new ConsultationRepository(readContext);
                var byId = await repository.GetByIdAsync(consultationId);
                var searchResults = await repository.SearchAsync("Ada");

                Assert.NotNull(byId);
                Assert.Equal("Mora", byId!.Pet?.Name);
                Assert.Equal("Ada Lovelace", byId.Pet?.Client?.FullName);
                Assert.Equal("Dr. House", byId.Veterinarian?.DisplayName);
                Assert.Equal("Dental review", byId.Appointment?.Motive);
                Assert.Equal("Ada Lovelace", byId.Appointment?.Client?.FullName);

                var searched = Assert.Single(searchResults);
                Assert.Equal(consultationId, searched.Id);
                Assert.Equal("Mora", searched.Pet?.Name);
                Assert.Equal("Ada Lovelace", searched.Pet?.Client?.FullName);
                Assert.Equal("Dr. House", searched.Veterinarian?.DisplayName);
                Assert.Equal("Dental review", searched.Appointment?.Motive);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task ConsultationRepository_ListByPetAsync_FiltersAndOrdersWithHydratedRelations()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = new DbContextOptionsBuilder<VeterinaryDbContext>().UseSqlite(connectionString).Options;
            int selectedPetId;
            int latestSelectedConsultationId;
            int sameDateHigherIdConsultationId;
            int sameDateLowerIdConsultationId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var doctor = await SeedVeterinarianAsync(setupContext, "dr.history", "Dr. History");
                var client = await SeedClientAsync(setupContext, "Ada Lovelace");
                setupContext.Pets.AddRange(
                    new Pet { Name = "Mora", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female },
                    new Pet { Name = "Luna", Species = "Cat", ClientId = client.Id, Sex = PetSex.Female });
                await setupContext.SaveChangesAsync();

                var pets = await setupContext.Pets
                    .Include(model => model.Client)
                    .OrderBy(model => model.Name)
                    .ToListAsync();
                var mora = pets.Single(pet => pet.Name == "Mora");
                var luna = pets.Single(pet => pet.Name == "Luna");
                var appointmentRepository = new AppointmentRepository(setupContext);
                var consultationRepository = new ConsultationRepository(setupContext);

                var appointment = new Appointment
                {
                    ClientId = client.Id,
                    AssignedDoctorUserId = doctor.Id,
                    ScheduledAt = new DateTime(2026, 6, 28, 14, 0, 0),
                    Motive = "Dental review",
                    Status = AppointmentStatus.Completed,
                    AttendingPets = [new AppointmentPet { PetId = mora.Id }]
                };
                await appointmentRepository.SaveAsync(appointment);

                var olderSelected = new Consultation
                {
                    PetId = mora.Id,
                    Pet = mora,
                    AppointmentId = appointment.Id,
                    Appointment = appointment,
                    VeterinarianUserId = doctor.Id,
                    Veterinarian = doctor,
                    PerformedAt = new DateTime(2026, 6, 28, 14, 45, 0),
                    Symptoms = "Older selected consultation",
                    Fee = 80m
                };
                await consultationRepository.SaveAsync(olderSelected);

                var sameDateHigherId = new Consultation
                {
                    PetId = mora.Id,
                    Pet = mora,
                    VeterinarianUserId = doctor.Id,
                    Veterinarian = doctor,
                    PerformedAt = new DateTime(2026, 6, 28, 14, 45, 0),
                    Symptoms = "Same date higher id",
                    Fee = 85m
                };
                await consultationRepository.SaveAsync(sameDateHigherId);

                var latestSelected = new Consultation
                {
                    PetId = mora.Id,
                    Pet = mora,
                    VeterinarianUserId = doctor.Id,
                    Veterinarian = doctor,
                    PerformedAt = new DateTime(2026, 6, 29, 9, 0, 0),
                    Symptoms = "Latest selected consultation",
                    Fee = 95m
                };
                await consultationRepository.SaveAsync(latestSelected);

                await consultationRepository.SaveAsync(new Consultation
                {
                    PetId = luna.Id,
                    Pet = luna,
                    VeterinarianUserId = doctor.Id,
                    Veterinarian = doctor,
                    PerformedAt = new DateTime(2026, 6, 30, 9, 0, 0),
                    Symptoms = "Other pet consultation",
                    Fee = 60m
                });

                selectedPetId = mora.Id;
                latestSelectedConsultationId = latestSelected.Id;
                sameDateHigherIdConsultationId = sameDateHigherId.Id;
                sameDateLowerIdConsultationId = olderSelected.Id;
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var consultations = await new ConsultationRepository(readContext).ListByPetAsync(selectedPetId);

                Assert.Equal(
                    [latestSelectedConsultationId, sameDateHigherIdConsultationId, sameDateLowerIdConsultationId],
                    consultations.Select(consultation => consultation.Id));
                Assert.All(consultations, consultation => Assert.Equal(selectedPetId, consultation.PetId));
                Assert.All(consultations, consultation => Assert.Equal("Mora", consultation.Pet?.Name));
                Assert.All(consultations, consultation => Assert.Equal("Ada Lovelace", consultation.Pet?.Client?.FullName));
                Assert.All(consultations, consultation => Assert.Equal("Dr. History", consultation.Veterinarian?.DisplayName));

                var consultationWithAppointment = Assert.Single(consultations.Where(consultation => consultation.AppointmentId.HasValue));
                Assert.Equal("Dental review", consultationWithAppointment.Appointment?.Motive);
                Assert.Equal("Ada Lovelace", consultationWithAppointment.Appointment?.Client?.FullName);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task ConsultationRepository_ReloadsWithHydratedProductUsageAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            int consultationId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var doctor = await SeedVeterinarianAsync(setupContext, "dr.usage", "Dr. Usage");
                var client = await SeedClientAsync(setupContext, "Ada Lovelace");
                setupContext.Pets.Add(new Pet { Name = "Mora", Species = "Dog", ClientId = client.Id, Sex = PetSex.Female });
                await setupContext.SaveChangesAsync();
                var product = await SeedProductAsync(setupContext, "Bandage", currentStock: 10);
                var pet = await setupContext.Pets.SingleAsync(model => model.Name == "Mora");

                var consultation = new Consultation
                {
                    PetId = pet.Id,
                    VeterinarianUserId = doctor.Id,
                    PerformedAt = new DateTime(2026, 6, 29, 9, 0, 0),
                    Symptoms = "Wound care",
                    Fee = 50m
                };

                await new ConsultationRepository(setupContext).SaveWithProductUsageAsync(
                    consultation,
                    [new ConsultationProductUsage { ProductId = product.Id, Quantity = 2 }],
                    new Dictionary<int, int> { [product.Id] = -2 });
                consultationId = consultation.Id;
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var consultation = await new ConsultationRepository(readContext).GetByIdAsync(consultationId);
                var usage = Assert.Single(consultation!.ProductUsages);

                Assert.Equal(2, usage.Quantity);
                Assert.Equal("Bandage", usage.Product?.Description);
                Assert.Equal(8, await readContext.Products.Where(product => product.Description == "Bandage").Select(product => product.CurrentStock).SingleAsync());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task ConsultationRepository_RollsBackConsultationUsageAndStock_WhenStockPersistenceFails()
    {
        await using var context = CreateContext();
        var doctor = await SeedVeterinarianAsync(context, "dr.rollback", "Dr. Rollback");
        var client = await SeedClientAsync(context, "Grace Hopper");
        context.Pets.Add(new Pet { Name = "Compiler", Species = "Cat", ClientId = client.Id, Sex = PetSex.Female });
        await context.SaveChangesAsync();
        var product = await SeedProductAsync(context, "Syringe", currentStock: 5);
        var pet = await context.Pets.SingleAsync(model => model.Name == "Compiler");

        var consultation = new Consultation
        {
            PetId = pet.Id,
            VeterinarianUserId = doctor.Id,
            PerformedAt = new DateTime(2026, 6, 29, 10, 0, 0),
            Symptoms = "Vaccination",
            Fee = 80m
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => new ConsultationRepository(context).SaveWithProductUsageAsync(
            consultation,
            [new ConsultationProductUsage { ProductId = product.Id, Quantity = 3 }],
            new Dictionary<int, int>
            {
                [product.Id] = -3,
                [999_999] = -1
            }));

        Assert.Equal(0, await context.Consultations.CountAsync());
        Assert.Equal(0, await context.ConsultationProductUsages.CountAsync());
        Assert.Equal(5, await context.Products.Where(current => current.Id == product.Id).Select(current => current.CurrentStock).SingleAsync());
    }

    [Fact]
    public async Task DatabaseInitializer_CreatesProductSchemaIdempotently_WithForeignKeysAndIndexes()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);

            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            Assert.Equal(1, await CountTablesAsync(verifyContext, "ProductTypes"));
            Assert.Equal(1, await CountTablesAsync(verifyContext, "Suppliers"));
            Assert.Equal(1, await CountTablesAsync(verifyContext, "Products"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_ProductTypes_Description"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Suppliers_Name"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Products_Description"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Products_ProductTypeId"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Products_SupplierId"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Products_CurrentStock_MinimumStock"));

            var type = new ProductType { Description = "Medication" };
            var supplier = new Supplier { Name = "Vet Supplies" };
            verifyContext.ProductTypes.Add(type);
            verifyContext.Suppliers.Add(supplier);
            await verifyContext.SaveChangesAsync();

            var repository = new ProductRepository(verifyContext);
            await repository.SaveProductAsync(new Product
            {
                Description = "Antibiotic",
                ProductTypeId = type.Id,
                SupplierId = supplier.Id,
                CostPrice = 10.50m,
                SalePrice = 15.75m,
                CurrentStock = 4,
                MinimumStock = 5
            });

            var saved = await verifyContext.Products.SingleAsync(product => product.Description == "Antibiotic");
            Assert.Equal(type.Id, saved.ProductTypeId);
            Assert.Equal(supplier.Id, saved.SupplierId);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task DatabaseInitializer_CreatesSalesSchemaIdempotently_WithForeignKeysAndIndexes()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);

            await InitializeDatabaseAsync(options);
            await InitializeDatabaseAsync(options);

            await using var verifyContext = new VeterinaryDbContext(options);
            Assert.Equal(1, await CountTablesAsync(verifyContext, "Sales"));
            Assert.Equal(1, await CountTablesAsync(verifyContext, "SaleLines"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Sales_ClientId"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Sales_SoldAt"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_Sales_IsActive"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_SaleLines_SaleId"));
            Assert.Equal(1, await CountIndexesAsync(verifyContext, "IX_SaleLines_ProductId"));

            var client = await SeedClientAsync(verifyContext, "Sales Client");
            var product = await SeedProductAsync(verifyContext, "Sales Product", currentStock: 6);
            product.SalePrice = 4.5m;
            await verifyContext.SaveChangesAsync();

            var sale = new Sale { ClientId = client.Id, SoldAt = new DateTime(2026, 7, 1, 11, 30, 0) };
            sale.ReplaceLines([new SaleLine { ProductId = product.Id, Quantity = 2, UnitPrice = product.SalePrice }]);

            await new SaleRepository(verifyContext).SaveAsync(
                sale,
                sale.Lines.Cast<SaleLine>().ToList(),
                new Dictionary<int, int> { [product.Id] = -2 });

            Assert.Equal(1, await verifyContext.Sales.CountAsync(current => current.Id == sale.Id));
            Assert.Equal(1, await verifyContext.SaleLines.CountAsync(line => line.SaleId == sale.Id && line.ProductId == product.Id));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task ProductRepository_ReloadsAndSearchesWithHydratedLookupsAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            int productId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var repository = new ProductRepository(setupContext);
                var type = new ProductType { Description = "Food" };
                var supplier = new Supplier { Name = "Healthy Pets", Email = "orders@example.test" };

                await repository.SaveTypeAsync(type);
                await repository.SaveSupplierAsync(supplier);
                await repository.SaveProductAsync(new Product
                {
                    Description = "Senior dog food",
                    ProductTypeId = type.Id,
                    SupplierId = supplier.Id,
                    CostPrice = 20m,
                    SalePrice = 32m,
                    CurrentStock = 2,
                    MinimumStock = 3
                });

                productId = (await setupContext.Products.SingleAsync()).Id;
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var repository = new ProductRepository(readContext);

                var byId = await repository.GetByIdAsync(productId);
                var searchByType = await repository.SearchAsync("Food");
                var searchBySupplier = await repository.SearchAsync("Healthy");
                var lowStock = await repository.SearchAsync(null, lowStockOnly: true);

                Assert.NotNull(byId);
                Assert.Equal("Food", byId!.ProductType?.Description);
                Assert.Equal("Healthy Pets", byId.Supplier?.Name);
                Assert.Equal(productId, Assert.Single(searchByType).Id);
                Assert.Equal(productId, Assert.Single(searchBySupplier).Id);
                Assert.Equal(productId, Assert.Single(lowStock).Id);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task ProductRepository_PersistsLookups_AndDetectsActiveDuplicates()
    {
        await using var context = CreateContext();
        var repository = new ProductRepository(context);

        var activeType = new ProductType { Description = "Medication" };
        var inactiveType = new ProductType { Description = "Medication", IsActive = false };
        var activeSupplier = new Supplier { Name = "Vet Supplies" };
        var inactiveSupplier = new Supplier { Name = "Vet Supplies", IsActive = false };

        await repository.SaveTypeAsync(activeType);
        await repository.SaveTypeAsync(inactiveType);
        await repository.SaveSupplierAsync(activeSupplier);
        await repository.SaveSupplierAsync(inactiveSupplier);

        var duplicateType = await repository.GetActiveTypeByDescriptionAsync("Medication");
        var duplicateSupplier = await repository.GetActiveSupplierByNameAsync("Vet Supplies");
        var activeTypes = await repository.ListTypesAsync();
        var allTypes = await repository.ListTypesAsync(activeOnly: false);
        var activeSuppliers = await repository.ListSuppliersAsync();
        var allSuppliers = await repository.ListSuppliersAsync(activeOnly: false);

        Assert.Equal(activeType.Id, duplicateType?.Id);
        Assert.Equal(activeSupplier.Id, duplicateSupplier?.Id);
        Assert.Single(activeTypes);
        Assert.Equal(2, allTypes.Count);
        Assert.Single(activeSuppliers);
        Assert.Equal(2, allSuppliers.Count);
    }

    [Fact]
    public async Task SaleRepository_ReloadsWithPersistedTotalsAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            int saleId;
            int productId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var client = await SeedClientAsync(setupContext, "Linus Torvalds");
                var product = await SeedProductAsync(setupContext, "Leash", currentStock: 10);
                product.SalePrice = 3.25m;
                await setupContext.SaveChangesAsync();

                var sale = new Sale { ClientId = client.Id, SoldAt = new DateTime(2026, 7, 2, 10, 15, 0) };
                sale.ReplaceLines([new SaleLine { ProductId = product.Id, Quantity = 3, UnitPrice = product.SalePrice }]);

                await new SaleRepository(setupContext).SaveAsync(
                    sale,
                    sale.Lines.Cast<SaleLine>().ToList(),
                    new Dictionary<int, int> { [product.Id] = -3 });

                saleId = sale.Id;
                productId = product.Id;
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var sale = await new SaleRepository(readContext).GetByIdAsync(saleId);
                var line = Assert.Single(sale!.Lines);

                Assert.Equal("Linus Torvalds", sale.Client?.FullName);
                Assert.True(sale.IsActive);
                Assert.Equal(new DateTime(2026, 7, 2, 10, 15, 0), sale.SoldAt);
                Assert.Equal(9.75m, sale.TotalAmount);
                Assert.Equal(3, line.Quantity);
                Assert.Equal(3.25m, line.UnitPrice);
                Assert.Equal(9.75m, line.LineTotal);
                Assert.Equal("Leash", line.Product?.Description);
                Assert.Equal(7, await readContext.Products.Where(product => product.Id == productId).Select(product => product.CurrentStock).SingleAsync());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public async Task SaleRepository_SoftDelete_RestoresStockOnceAndPersistsInactiveFlagAcrossContextRestart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        try
        {
            var options = CreateSqliteOptions(connectionString);
            int saleId;
            int productId;

            await using (var setupContext = new VeterinaryDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var client = await SeedClientAsync(setupContext, "Margaret Hamilton");
                var product = await SeedProductAsync(setupContext, "Shampoo", currentStock: 9);

                var sale = new Sale { ClientId = client.Id, SoldAt = new DateTime(2026, 7, 3, 9, 0, 0) };
                sale.ReplaceLines([new SaleLine { ProductId = product.Id, Quantity = 4, UnitPrice = product.SalePrice }]);

                await new SaleRepository(setupContext).SaveAsync(
                    sale,
                    sale.Lines.Cast<SaleLine>().ToList(),
                    new Dictionary<int, int> { [product.Id] = -4 });

                saleId = sale.Id;
                productId = product.Id;
            }

            await using (var deleteContext = new VeterinaryDbContext(options))
            {
                var repository = new SaleRepository(deleteContext);
                await repository.SoftDeleteAsync(saleId);
                await repository.SoftDeleteAsync(saleId);
            }

            await using (var readContext = new VeterinaryDbContext(options))
            {
                var sale = await new SaleRepository(readContext).GetByIdAsync(saleId);

                Assert.NotNull(sale);
                Assert.False(sale!.IsActive);
                Assert.Equal(9, await readContext.Products.Where(product => product.Id == productId).Select(product => product.CurrentStock).SingleAsync());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public void AddVeterinaryInfrastructure_RegistersAppointmentConsultationProductSalesAndUserAdministrationServices()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        try
        {
            var services = new ServiceCollection();
            services.AddVeterinaryInfrastructure(databasePath);

            using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            using var scope = provider.CreateScope();

            Assert.NotNull(scope.ServiceProvider.GetRequiredService<IAppointmentRepository>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<IConsultationRepository>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<IProductRepository>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<ISaleRepository>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<UserAdministrationService>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<AppointmentService>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<ConsultationService>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<ProductService>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<SaleService>());
        }
        finally
        {
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    private static VeterinaryDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<VeterinaryDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        var context = new VeterinaryDbContext(options);
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        return context;
    }

    private static DbContextOptions<VeterinaryDbContext> CreateSqliteOptions(string connectionString) =>
        new DbContextOptionsBuilder<VeterinaryDbContext>()
            .UseSqlite(connectionString)
            .Options;

    private static async Task InitializeDatabaseAsync(DbContextOptions<VeterinaryDbContext> options)
    {
        await using var context = new VeterinaryDbContext(options);
        var initializer = new DatabaseInitializer(context, new SeedData(new Pbkdf2PasswordHasher()));
        await initializer.InitializeAsync();
    }

    private static async Task PrepareLegacyV1OnlyDemoDatabaseAsync(DbContextOptions<VeterinaryDbContext> options)
    {
        await InitializeDatabaseAsync(options);

        await using var context = new VeterinaryDbContext(options);

        var demoPets = await context.Pets
            .Where(pet => pet.Name == "Mora" || pet.Name == "Toby" || pet.Name == "Luna")
            .ToListAsync();

        foreach (var pet in demoPets)
        {
            pet.BreedId = null;
            pet.LegacyBreed = null;
        }

        var productDescriptions = new[]
        {
            "Canine Distemper Vaccine",
            "Feline Dewormer",
            "Sterile Bandage Pack",
            "Otic Cleaner"
        };
        var supplierNames = new[] { "VetLife Labs", "AnimalCare Wholesale" };
        var productTypeDescriptions = new[] { "Vaccines", "Medication", "Supplies" };
        var breedDescriptions = new[] { "Poodle", "Labrador Retriever", "Siamese" };

        context.SaleLines.RemoveRange(await context.SaleLines.ToListAsync());
        context.Sales.RemoveRange(await context.Sales.ToListAsync());
        context.ConsultationProductUsages.RemoveRange(await context.ConsultationProductUsages.ToListAsync());
        context.Consultations.RemoveRange(await context.Consultations.ToListAsync());
        context.Products.RemoveRange(await context.Products.Where(product => productDescriptions.Contains(product.Description)).ToListAsync());
        context.Suppliers.RemoveRange(await context.Suppliers.Where(supplier => supplierNames.Contains(supplier.Name)).ToListAsync());
        context.ProductTypes.RemoveRange(await context.ProductTypes.Where(type => productTypeDescriptions.Contains(type.Description)).ToListAsync());
        context.Breeds.RemoveRange(await context.Breeds.Where(breed => breedDescriptions.Contains(breed.Description)).ToListAsync());
        context.SeedRuns.RemoveRange(await context.SeedRuns.Where(seedRun => seedRun.Key == SeedData.ExpandedDemoSeedKey).ToListAsync());

        await context.SaveChangesAsync();
    }

    private static async Task AssertExpandedDemoSliceAsync(VeterinaryDbContext context)
    {
        Assert.Equal(3, await context.ProductTypes.CountAsync());
        Assert.Equal(2, await context.Suppliers.CountAsync());
        Assert.Equal(4, await context.Products.CountAsync());
        Assert.Equal(3, await context.Breeds.CountAsync());
        Assert.Equal(2, await context.Consultations.CountAsync());
        Assert.Equal(3, await context.ConsultationProductUsages.CountAsync());
        Assert.Equal(2, await context.Sales.CountAsync());
        Assert.Equal(3, await context.SaleLines.CountAsync());

        var moraBreed = await context.Pets
            .Where(pet => pet.Name == "Mora")
            .Select(pet => pet.BreedLookup!.Description)
            .SingleAsync();
        Assert.Equal("Poodle", moraBreed);
    }

    private static async Task CreateLegacyPetDatabaseAsync(string connectionString, params LegacyPetRow[] pets)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                CREATE TABLE "Clients" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Clients" PRIMARY KEY AUTOINCREMENT,
                    "FullName" TEXT NOT NULL,
                    "DocumentNumber" TEXT NULL,
                    "Phone" TEXT NULL,
                    "Email" TEXT NULL,
                    "Address" TEXT NULL,
                    "Notes" TEXT NULL,
                    "IsActive" INTEGER NOT NULL,
                    "CreatedAtUtc" TEXT NOT NULL
                );

                CREATE TABLE "Pets" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Pets" PRIMARY KEY AUTOINCREMENT,
                    "Name" TEXT NOT NULL,
                    "Species" TEXT NOT NULL,
                    "Breed" TEXT NULL,
                    "BirthDate" TEXT NULL,
                    "Sex" TEXT NOT NULL,
                    "Color" TEXT NULL,
                    "Observations" TEXT NULL,
                    "IsActive" INTEGER NOT NULL,
                    "CreatedAtUtc" TEXT NOT NULL,
                    "ClientId" INTEGER NOT NULL,
                    CONSTRAINT "FK_Pets_Clients_ClientId" FOREIGN KEY ("ClientId") REFERENCES "Clients" ("Id") ON DELETE RESTRICT
                );

                CREATE TABLE "SeedRuns" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_SeedRuns" PRIMARY KEY AUTOINCREMENT,
                    "Key" TEXT NOT NULL,
                    "CompletedAtUtc" TEXT NOT NULL
                );

                CREATE UNIQUE INDEX "IX_SeedRuns_Key" ON "SeedRuns" ("Key");
                """;

            await command.ExecuteNonQueryAsync();
        }

        var clientIds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var documentNumber in pets.Select(pet => pet.ClientDocumentNumber).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await using var clientCommand = connection.CreateCommand();
            clientCommand.CommandText =
                "INSERT INTO \"Clients\" (\"FullName\", \"DocumentNumber\", \"Phone\", \"IsActive\", \"CreatedAtUtc\") VALUES ($name, $documentNumber, '555-0000', 1, $createdAtUtc); SELECT last_insert_rowid();";
            clientCommand.Parameters.AddWithValue("$name", $"Legacy {documentNumber}");
            clientCommand.Parameters.AddWithValue("$documentNumber", documentNumber);
            clientCommand.Parameters.AddWithValue("$createdAtUtc", DateTime.UtcNow.ToString("O"));
            clientIds[documentNumber] = (long)(await clientCommand.ExecuteScalarAsync())!;
        }

        foreach (var pet in pets)
        {
            await using var petCommand = connection.CreateCommand();
            petCommand.CommandText =
                "INSERT INTO \"Pets\" (\"Name\", \"Species\", \"Breed\", \"Sex\", \"IsActive\", \"CreatedAtUtc\", \"ClientId\") VALUES ($name, $species, $breed, $sex, 1, $createdAtUtc, $clientId);";
            petCommand.Parameters.AddWithValue("$name", pet.Name);
            petCommand.Parameters.AddWithValue("$species", pet.Species);
            petCommand.Parameters.AddWithValue("$breed", (object?)pet.Breed ?? DBNull.Value);
            petCommand.Parameters.AddWithValue("$sex", PetSex.Unknown.ToString());
            petCommand.Parameters.AddWithValue("$createdAtUtc", DateTime.UtcNow.ToString("O"));
            petCommand.Parameters.AddWithValue("$clientId", clientIds[pet.ClientDocumentNumber]);
            await petCommand.ExecuteNonQueryAsync();
        }

        await using var seedRunCommand = connection.CreateCommand();
        seedRunCommand.CommandText =
            "INSERT INTO \"SeedRuns\" (\"Key\", \"CompletedAtUtc\") VALUES ($key, $completedAtUtc);";
        seedRunCommand.Parameters.AddWithValue("$key", SeedData.DemoSeedKey);
        seedRunCommand.Parameters.AddWithValue("$completedAtUtc", DateTime.UtcNow.ToString("O"));
        await seedRunCommand.ExecuteNonQueryAsync();
    }

    private static async Task<AppUser> SeedVeterinarianAsync(VeterinaryDbContext context, string username, string displayName)
    {
        var role = await context.Roles.SingleOrDefaultAsync(model => model.Name == RoleName.Veterinarian);
        if (role is null)
        {
            role = new Role { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Vet" };
            context.Roles.Add(role);
            await context.SaveChangesAsync();
        }

        var user = new AppUser { Username = username, DisplayName = displayName, PasswordHash = "hash", RoleId = role.Id };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static async Task<Client> SeedClientAsync(VeterinaryDbContext context, string fullName)
    {
        var client = new Client { FullName = fullName };
        context.Clients.Add(client);
        await context.SaveChangesAsync();
        return client;
    }

    private static async Task<Product> SeedProductAsync(VeterinaryDbContext context, string description, int currentStock)
    {
        var type = new ProductType { Description = $"Type {description}" };
        var supplier = new Supplier { Name = $"Supplier {description}" };
        context.ProductTypes.Add(type);
        context.Suppliers.Add(supplier);
        await context.SaveChangesAsync();

        var product = new Product
        {
            Description = description,
            ProductTypeId = type.Id,
            SupplierId = supplier.Id,
            CostPrice = 1m,
            SalePrice = 2m,
            CurrentStock = currentStock,
            MinimumStock = 0
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product;
    }

    private static async Task<int> CountTablesAsync(VeterinaryDbContext context, string tableName)
        => await CountSqliteObjectsAsync(context, "table", tableName);

    private static async Task<int> CountIndexesAsync(VeterinaryDbContext context, string indexName)
        => await CountSqliteObjectsAsync(context, "index", indexName);

    private static async Task<int> CountSqliteObjectsAsync(VeterinaryDbContext context, string type, string name)
    {
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = $type AND name = $name;";

        var typeParameter = command.CreateParameter();
        typeParameter.ParameterName = "$type";
        typeParameter.Value = type;
        command.Parameters.Add(typeParameter);

        var nameParameter = command.CreateParameter();
        nameParameter.ParameterName = "$name";
        nameParameter.Value = name;
        command.Parameters.Add(nameParameter);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    private static async Task<int> CountPetsWithoutSpeciesIdAsync(VeterinaryDbContext context)
    {
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM \"Pets\" WHERE \"SpeciesId\" IS NULL OR \"SpeciesId\" = 0;";
        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    private static ICurrentSession SignedIn(string role)
    {
        var session = new TestSession();
        session.SignIn(new CurrentUser(1, "user", "Test User", role));
        return session;
    }

    private sealed record LegacyPetRow(string ClientDocumentNumber, string Name, string Species, string? Breed);

    private sealed class TestSession : ICurrentSession
    {
        public CurrentUser? User { get; private set; }
        public bool IsAuthenticated => User is not null;
        public void SignIn(CurrentUser user) => User = user;
        public void SignOut() => User = null;
    }
}
