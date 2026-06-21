using Microsoft.EntityFrameworkCore;

namespace VeterinaryApp.Infrastructure.Persistence;

public sealed class DatabaseInitializer(VeterinaryDbContext dbContext, SeedData seedData)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        await EnsureCoreSchemaAsync(cancellationToken);
        await EnsureClientPetSchemaAsync(cancellationToken);
        await EnsureAppointmentSchemaAsync(cancellationToken);
        await EnsureConsultationSchemaAsync(cancellationToken);
        await EnsureProductSchemaAsync(cancellationToken);
        await EnsureConsultationProductUsageSchemaAsync(cancellationToken);
        await EnsureSalesSchemaAsync(cancellationToken);
        await EnsureSeedRunSchemaAsync(cancellationToken);
        await seedData.SeedAsync(dbContext, cancellationToken);
    }

    private async Task EnsureCoreSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Roles" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Roles" PRIMARY KEY,
                "Name" TEXT NOT NULL,
                "Description" TEXT NOT NULL
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Users" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY AUTOINCREMENT,
                "Username" TEXT NOT NULL,
                "DisplayName" TEXT NOT NULL,
                "PasswordHash" TEXT NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "RoleId" INTEGER NOT NULL,
                CONSTRAINT "FK_Users_Roles_RoleId" FOREIGN KEY ("RoleId") REFERENCES "Roles" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Roles_Name\" ON \"Roles\" (\"Name\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Users_Username\" ON \"Users\" (\"Username\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Users_RoleId\" ON \"Users\" (\"RoleId\");", cancellationToken);
    }

    private async Task EnsureClientPetSchemaAsync(CancellationToken cancellationToken)
    {
        await EnsurePetTaxonomySchemaAsync(cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Clients" (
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
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Pets" (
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
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Clients_FullName\" ON \"Clients\" (\"FullName\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Clients_DocumentNumber\" ON \"Clients\" (\"DocumentNumber\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Pets_Name\" ON \"Pets\" (\"Name\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Pets_ClientId\" ON \"Pets\" (\"ClientId\");", cancellationToken);

        await EnsureColumnExistsAsync("Pets", "SpeciesId", "INTEGER NULL", cancellationToken);
        await EnsureColumnExistsAsync("Pets", "BreedId", "INTEGER NULL", cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Pets_SpeciesId\" ON \"Pets\" (\"SpeciesId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Pets_BreedId\" ON \"Pets\" (\"BreedId\");", cancellationToken);

        await CanonicalizeLegacyPetTaxonomyAsync(cancellationToken);
        await BackfillPetTaxonomyAsync(cancellationToken);

        var petsWithoutSpecies = await CountPetsWithoutSpeciesAsync(cancellationToken);
        if (petsWithoutSpecies > 0)
        {
            throw new InvalidOperationException($"Pet taxonomy migration failed: {petsWithoutSpecies} pet(s) remain without SpeciesId.");
        }
    }

    private async Task EnsurePetTaxonomySchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Species" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Species" PRIMARY KEY AUTOINCREMENT,
                "Description" TEXT NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Breeds" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Breeds" PRIMARY KEY AUTOINCREMENT,
                "Description" TEXT NOT NULL,
                "SpeciesId" INTEGER NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_Breeds_Species_SpeciesId" FOREIGN KEY ("SpeciesId") REFERENCES "Species" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Species_Description\" ON \"Species\" (\"Description\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Species_IsActive\" ON \"Species\" (\"IsActive\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Breeds_SpeciesId\" ON \"Breeds\" (\"SpeciesId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Breeds_SpeciesId_Description\" ON \"Breeds\" (\"SpeciesId\", \"Description\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Breeds_IsActive\" ON \"Breeds\" (\"IsActive\");", cancellationToken);

        const int dogSpeciesId = VeterinaryApp.Domain.Pets.Species.DogId;
        const int catSpeciesId = VeterinaryApp.Domain.Pets.Species.CatId;
        const string dogDescription = VeterinaryApp.Domain.Pets.Species.DogDescription;
        const string catDescription = VeterinaryApp.Domain.Pets.Species.CatDescription;
        var canonicalSeedTimestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToString("O");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT OR IGNORE INTO \"Species\" (\"Id\", \"Description\", \"IsActive\", \"CreatedAtUtc\") VALUES ({dogSpeciesId}, {dogDescription}, {true}, {canonicalSeedTimestamp});",
            cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT OR IGNORE INTO \"Species\" (\"Id\", \"Description\", \"IsActive\", \"CreatedAtUtc\") VALUES ({catSpeciesId}, {catDescription}, {true}, {canonicalSeedTimestamp});",
            cancellationToken);
    }

    private async Task CanonicalizeLegacyPetTaxonomyAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Pets"
            SET "Species" = CASE
                WHEN trim("Species") = '' THEN "Species"
                WHEN lower(trim("Species")) = 'dog' THEN 'Perro'
                WHEN lower(trim("Species")) = 'cat' THEN 'Gato'
                ELSE trim("Species")
            END
            WHERE "Species" IS NOT NULL;
            """,
            cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Pets"
            SET "Breed" = NULL
            WHERE "Breed" IS NOT NULL AND trim("Breed") = '';
            """,
            cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Pets"
            SET "Breed" = trim("Breed")
            WHERE "Breed" IS NOT NULL AND trim("Breed") <> "Breed";
            """,
            cancellationToken);
    }

    private async Task BackfillPetTaxonomyAsync(CancellationToken cancellationToken)
    {
        var createdAtUtc = DateTime.UtcNow.ToString("O");

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "Species" ("Description", "IsActive", "CreatedAtUtc")
            SELECT source."Description", {true}, {createdAtUtc}
            FROM (
                SELECT DISTINCT trim("Species") AS "Description"
                FROM "Pets"
                WHERE "Species" IS NOT NULL AND trim("Species") <> ''
            ) AS source
            WHERE NOT EXISTS (
                SELECT 1
                FROM "Species" existing
                WHERE lower(existing."Description") = lower(source."Description")
            );
            """,
            cancellationToken);

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "Breeds" ("Description", "SpeciesId", "IsActive", "CreatedAtUtc")
            SELECT source."Description", species."Id", {true}, {createdAtUtc}
            FROM (
                SELECT DISTINCT trim("Breed") AS "Description", trim("Species") AS "SpeciesDescription"
                FROM "Pets"
                WHERE "Breed" IS NOT NULL
                  AND trim("Breed") <> ''
                  AND "Species" IS NOT NULL
                  AND trim("Species") <> ''
            ) AS source
            INNER JOIN "Species" species
                ON lower(species."Description") = lower(source."SpeciesDescription")
            WHERE NOT EXISTS (
                SELECT 1
                FROM "Breeds" existing
                WHERE existing."SpeciesId" = species."Id"
                  AND lower(existing."Description") = lower(source."Description")
            );
            """,
            cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Pets"
            SET "SpeciesId" = (
                SELECT species."Id"
                FROM "Species" species
                WHERE lower(species."Description") = lower(trim("Pets"."Species"))
                LIMIT 1
            )
            WHERE ("SpeciesId" IS NULL OR "SpeciesId" = 0)
              AND "Species" IS NOT NULL
              AND trim("Species") <> '';
            """,
            cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Pets"
            SET "BreedId" = (
                SELECT breed."Id"
                FROM "Breeds" breed
                WHERE breed."SpeciesId" = "Pets"."SpeciesId"
                  AND lower(breed."Description") = lower(trim("Pets"."Breed"))
                LIMIT 1
            )
            WHERE "BreedId" IS NULL
              AND "Breed" IS NOT NULL
              AND trim("Breed") <> ''
              AND "SpeciesId" IS NOT NULL;
            """,
            cancellationToken);
    }

    private async Task EnsureColumnExistsAsync(string tableName, string columnName, string columnDefinition, CancellationToken cancellationToken)
    {
        if (await ColumnExistsAsync(tableName, columnName, cancellationToken))
        {
            return;
        }

        await dbContext.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {columnDefinition};", cancellationToken);
    }

    private async Task<bool> ColumnExistsAsync(string tableName, string columnName, CancellationToken cancellationToken)
    {
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"PRAGMA table_info(\"{tableName}\");";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<int> CountPetsWithoutSpeciesAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM \"Pets\" WHERE \"SpeciesId\" IS NULL OR \"SpeciesId\" = 0;";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    private async Task EnsureAppointmentSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Appointments" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Appointments" PRIMARY KEY AUTOINCREMENT,
                "ClientId" INTEGER NOT NULL,
                "ScheduledAt" TEXT NOT NULL,
                "Motive" TEXT NOT NULL,
                "AssignedDoctorUserId" INTEGER NULL,
                "Status" TEXT NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_Appointments_Clients_ClientId" FOREIGN KEY ("ClientId") REFERENCES "Clients" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Appointments_Users_AssignedDoctorUserId" FOREIGN KEY ("AssignedDoctorUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "AppointmentPets" (
                "AppointmentId" INTEGER NOT NULL,
                "PetId" INTEGER NOT NULL,
                CONSTRAINT "PK_AppointmentPets" PRIMARY KEY ("AppointmentId", "PetId"),
                CONSTRAINT "FK_AppointmentPets_Appointments_AppointmentId" FOREIGN KEY ("AppointmentId") REFERENCES "Appointments" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_AppointmentPets_Pets_PetId" FOREIGN KEY ("PetId") REFERENCES "Pets" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Appointments_ClientId\" ON \"Appointments\" (\"ClientId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Appointments_ScheduledAt\" ON \"Appointments\" (\"ScheduledAt\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Appointments_Status\" ON \"Appointments\" (\"Status\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Appointments_AssignedDoctorUserId\" ON \"Appointments\" (\"AssignedDoctorUserId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Appointments_AssignedDoctorUserId_ScheduledAt\" ON \"Appointments\" (\"AssignedDoctorUserId\", \"ScheduledAt\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_AppointmentPets_PetId\" ON \"AppointmentPets\" (\"PetId\");", cancellationToken);
    }

    private async Task EnsureConsultationSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Consultations" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Consultations" PRIMARY KEY AUTOINCREMENT,
                "PetId" INTEGER NOT NULL,
                "VeterinarianUserId" INTEGER NOT NULL,
                "AppointmentId" INTEGER NULL,
                "PerformedAt" TEXT NOT NULL,
                "Symptoms" TEXT NOT NULL,
                "Diagnosis" TEXT NULL,
                "Treatment" TEXT NULL,
                "Observations" TEXT NULL,
                "Fee" NUMERIC NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_Consultations_Pets_PetId" FOREIGN KEY ("PetId") REFERENCES "Pets" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Consultations_Users_VeterinarianUserId" FOREIGN KEY ("VeterinarianUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Consultations_Appointments_AppointmentId" FOREIGN KEY ("AppointmentId") REFERENCES "Appointments" ("Id") ON DELETE SET NULL
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Consultations_PetId\" ON \"Consultations\" (\"PetId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Consultations_VeterinarianUserId\" ON \"Consultations\" (\"VeterinarianUserId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Consultations_AppointmentId\" ON \"Consultations\" (\"AppointmentId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Consultations_PerformedAt\" ON \"Consultations\" (\"PerformedAt\");", cancellationToken);
    }

    private async Task EnsureSeedRunSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "SeedRuns" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_SeedRuns" PRIMARY KEY AUTOINCREMENT,
                "Key" TEXT NOT NULL,
                "CompletedAtUtc" TEXT NOT NULL
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SeedRuns_Key\" ON \"SeedRuns\" (\"Key\");", cancellationToken);
    }

    private async Task EnsureConsultationProductUsageSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "ConsultationProductUsages" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ConsultationProductUsages" PRIMARY KEY AUTOINCREMENT,
                "ConsultationId" INTEGER NOT NULL,
                "ProductId" INTEGER NOT NULL,
                "Quantity" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_ConsultationProductUsages_Consultations_ConsultationId" FOREIGN KEY ("ConsultationId") REFERENCES "Consultations" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_ConsultationProductUsages_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_ConsultationProductUsages_ConsultationId\" ON \"ConsultationProductUsages\" (\"ConsultationId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_ConsultationProductUsages_ProductId\" ON \"ConsultationProductUsages\" (\"ProductId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ConsultationProductUsages_ConsultationId_ProductId\" ON \"ConsultationProductUsages\" (\"ConsultationId\", \"ProductId\");", cancellationToken);
    }

    private async Task EnsureProductSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "ProductTypes" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ProductTypes" PRIMARY KEY AUTOINCREMENT,
                "Description" TEXT NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Suppliers" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Suppliers" PRIMARY KEY AUTOINCREMENT,
                "Name" TEXT NOT NULL,
                "Phone" TEXT NULL,
                "Email" TEXT NULL,
                "Address" TEXT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Products" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY AUTOINCREMENT,
                "Description" TEXT NOT NULL,
                "ProductTypeId" INTEGER NOT NULL,
                "SupplierId" INTEGER NOT NULL,
                "CostPrice" NUMERIC NOT NULL,
                "SalePrice" NUMERIC NOT NULL,
                "CurrentStock" INTEGER NOT NULL,
                "MinimumStock" INTEGER NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_Products_ProductTypes_ProductTypeId" FOREIGN KEY ("ProductTypeId") REFERENCES "ProductTypes" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Products_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_ProductTypes_Description\" ON \"ProductTypes\" (\"Description\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_ProductTypes_IsActive\" ON \"ProductTypes\" (\"IsActive\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Suppliers_Name\" ON \"Suppliers\" (\"Name\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Suppliers_IsActive\" ON \"Suppliers\" (\"IsActive\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Products_Description\" ON \"Products\" (\"Description\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Products_ProductTypeId\" ON \"Products\" (\"ProductTypeId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Products_SupplierId\" ON \"Products\" (\"SupplierId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Products_IsActive\" ON \"Products\" (\"IsActive\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Products_CurrentStock_MinimumStock\" ON \"Products\" (\"CurrentStock\", \"MinimumStock\");", cancellationToken);
    }

    private async Task EnsureSalesSchemaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "Sales" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Sales" PRIMARY KEY AUTOINCREMENT,
                "ClientId" INTEGER NOT NULL,
                "SoldAt" TEXT NOT NULL,
                "TotalAmount" NUMERIC NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_Sales_Clients_ClientId" FOREIGN KEY ("ClientId") REFERENCES "Clients" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "SaleLines" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_SaleLines" PRIMARY KEY AUTOINCREMENT,
                "SaleId" INTEGER NOT NULL,
                "ProductId" INTEGER NOT NULL,
                "Quantity" INTEGER NOT NULL,
                "UnitPrice" NUMERIC NOT NULL,
                "LineTotal" NUMERIC NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_SaleLines_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_SaleLines_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT
            );
            """, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Sales_ClientId\" ON \"Sales\" (\"ClientId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Sales_SoldAt\" ON \"Sales\" (\"SoldAt\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_Sales_IsActive\" ON \"Sales\" (\"IsActive\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_SaleLines_SaleId\" ON \"SaleLines\" (\"SaleId\");", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS \"IX_SaleLines_ProductId\" ON \"SaleLines\" (\"ProductId\");", cancellationToken);
    }
}

