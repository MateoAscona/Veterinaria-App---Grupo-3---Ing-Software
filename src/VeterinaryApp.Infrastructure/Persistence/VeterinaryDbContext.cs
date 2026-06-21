using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Consultations;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Sales;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Infrastructure.Persistence;

public sealed class VeterinaryDbContext(DbContextOptions<VeterinaryDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Species> Species => Set<Species>();
    public DbSet<Breed> Breeds => Set<Breed>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentPet> AppointmentPets => Set<AppointmentPet>();
    public DbSet<Consultation> Consultations => Set<Consultation>();
    public DbSet<ConsultationProductUsage> ConsultationProductUsages => Set<ConsultationProductUsage>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<SeedRun> SeedRuns => Set<SeedRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(role => role.Id);
            entity.Property(role => role.Id).ValueGeneratedNever();
            entity.Property(role => role.Name).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.HasIndex(role => role.Name).IsUnique();
            entity.Property(role => role.Description).HasMaxLength(200);
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Username).HasMaxLength(80).IsRequired();
            entity.HasIndex(user => user.Username).IsUnique();
            entity.Property(user => user.DisplayName).HasMaxLength(160).IsRequired();
            entity.Property(user => user.PasswordHash).IsRequired();
            entity.Property(user => user.IsActive).IsRequired();
            entity.Property(user => user.CreatedAtUtc).IsRequired();
            entity.HasOne(user => user.Role)
                .WithMany(role => role.Users)
                .HasForeignKey(user => user.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.ToTable("Clients");
            entity.HasKey(client => client.Id);
            entity.Property(client => client.FullName).HasMaxLength(120).IsRequired();
            entity.Property(client => client.DocumentNumber).HasMaxLength(40);
            entity.Property(client => client.Phone).HasMaxLength(40);
            entity.Property(client => client.Email).HasMaxLength(160);
            entity.Property(client => client.Address).HasMaxLength(220);
            entity.Property(client => client.Notes).HasMaxLength(500);
            entity.Property(client => client.IsActive).IsRequired();
            entity.Property(client => client.CreatedAtUtc).IsRequired();
            entity.HasIndex(client => client.FullName);
            entity.HasIndex(client => client.DocumentNumber);
        });

        modelBuilder.Entity<Species>(entity =>
        {
            entity.ToTable("Species");
            entity.HasKey(species => species.Id);
            entity.Property(species => species.Description).HasMaxLength(80).IsRequired();
            entity.Property(species => species.IsActive).IsRequired();
            entity.Property(species => species.CreatedAtUtc).IsRequired();
            entity.HasIndex(species => species.Description).IsUnique();
            entity.HasIndex(species => species.IsActive);
            entity.HasData(
                new Species
                {
                    Id = global::VeterinaryApp.Domain.Pets.Species.DogId,
                    Description = global::VeterinaryApp.Domain.Pets.Species.DogDescription,
                    IsActive = true,
                    CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                },
                new Species
                {
                    Id = global::VeterinaryApp.Domain.Pets.Species.CatId,
                    Description = global::VeterinaryApp.Domain.Pets.Species.CatDescription,
                    IsActive = true,
                    CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                });
        });

        modelBuilder.Entity<Breed>(entity =>
        {
            entity.ToTable("Breeds");
            entity.HasKey(breed => breed.Id);
            entity.Property(breed => breed.Description).HasMaxLength(100).IsRequired();
            entity.Property(breed => breed.IsActive).IsRequired();
            entity.Property(breed => breed.CreatedAtUtc).IsRequired();
            entity.HasIndex(breed => breed.SpeciesId);
            entity.HasIndex(breed => new { breed.SpeciesId, breed.Description }).IsUnique();
            entity.HasIndex(breed => breed.IsActive);
            entity.HasOne(breed => breed.Species)
                .WithMany(species => species.Breeds)
                .HasForeignKey(breed => breed.SpeciesId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Pet>(entity =>
        {
            entity.ToTable("Pets");
            entity.HasKey(pet => pet.Id);
            entity.Property(pet => pet.Name).HasMaxLength(120).IsRequired();
            entity.Property(pet => pet.LegacySpecies).HasColumnName("Species").HasMaxLength(80);
            entity.Property(pet => pet.LegacyBreed).HasColumnName("Breed").HasMaxLength(100);
            entity.Property(pet => pet.BirthDate).HasConversion<DateOnlyConverter>();
            entity.Property(pet => pet.Sex).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(pet => pet.Color).HasMaxLength(80);
            entity.Property(pet => pet.Observations).HasMaxLength(1000);
            entity.Property(pet => pet.IsActive).IsRequired();
            entity.Property(pet => pet.CreatedAtUtc).IsRequired();
            entity.HasIndex(pet => pet.Name);
            entity.HasIndex(pet => pet.ClientId);
            entity.HasIndex(pet => pet.SpeciesId);
            entity.HasIndex(pet => pet.BreedId);
            entity.HasOne(pet => pet.Client)
                .WithMany(client => client.Pets)
                .HasForeignKey(pet => pet.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(pet => pet.SpeciesLookup)
                .WithMany(species => species.Pets)
                .HasForeignKey(pet => pet.SpeciesId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(pet => pet.BreedLookup)
                .WithMany(breed => breed.Pets)
                .HasForeignKey(pet => pet.BreedId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.ToTable("Appointments");
            entity.HasKey(appointment => appointment.Id);
            entity.Property(appointment => appointment.ScheduledAt).IsRequired();
            entity.Property(appointment => appointment.Motive).HasMaxLength(250).IsRequired();
            entity.Property(appointment => appointment.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(appointment => appointment.CreatedAtUtc).IsRequired();
            entity.HasIndex(appointment => appointment.ClientId);
            entity.HasIndex(appointment => appointment.ScheduledAt);
            entity.HasIndex(appointment => appointment.Status);
            entity.HasIndex(appointment => appointment.AssignedDoctorUserId);
            entity.HasIndex(appointment => new { appointment.AssignedDoctorUserId, appointment.ScheduledAt }).IsUnique();
            entity.HasOne(appointment => appointment.Client)
                .WithMany()
                .HasForeignKey(appointment => appointment.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(appointment => appointment.AssignedDoctor)
                .WithMany()
                .HasForeignKey(appointment => appointment.AssignedDoctorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AppointmentPet>(entity =>
        {
            entity.ToTable("AppointmentPets");
            entity.HasKey(appointmentPet => new { appointmentPet.AppointmentId, appointmentPet.PetId });
            entity.HasIndex(appointmentPet => appointmentPet.PetId);
            entity.HasOne(appointmentPet => appointmentPet.Appointment)
                .WithMany(appointment => appointment.AttendingPets)
                .HasForeignKey(appointmentPet => appointmentPet.AppointmentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(appointmentPet => appointmentPet.Pet)
                .WithMany()
                .HasForeignKey(appointmentPet => appointmentPet.PetId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Consultation>(entity =>
        {
            entity.ToTable("Consultations");
            entity.HasKey(consultation => consultation.Id);
            entity.Property(consultation => consultation.PerformedAt).IsRequired();
            entity.Property(consultation => consultation.Symptoms).HasMaxLength(2000).IsRequired();
            entity.Property(consultation => consultation.Diagnosis).HasMaxLength(2000);
            entity.Property(consultation => consultation.Treatment).HasMaxLength(2000);
            entity.Property(consultation => consultation.Observations).HasMaxLength(2000);
            entity.Property(consultation => consultation.CreatedAtUtc).IsRequired();
            entity.HasIndex(consultation => consultation.PetId);
            entity.HasIndex(consultation => consultation.VeterinarianUserId);
            entity.HasIndex(consultation => consultation.AppointmentId);
            entity.HasIndex(consultation => consultation.PerformedAt);
            entity.HasOne(consultation => consultation.Pet)
                .WithMany()
                .HasForeignKey(consultation => consultation.PetId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(consultation => consultation.Veterinarian)
                .WithMany()
                .HasForeignKey(consultation => consultation.VeterinarianUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(consultation => consultation.Appointment)
                .WithMany()
                .HasForeignKey(consultation => consultation.AppointmentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ConsultationProductUsage>(entity =>
        {
            entity.ToTable("ConsultationProductUsages");
            entity.HasKey(usage => usage.Id);
            entity.Property(usage => usage.Quantity).IsRequired();
            entity.Property(usage => usage.CreatedAtUtc).IsRequired();
            entity.HasIndex(usage => usage.ConsultationId);
            entity.HasIndex(usage => usage.ProductId);
            entity.HasIndex(usage => new { usage.ConsultationId, usage.ProductId }).IsUnique();
            entity.HasOne(usage => usage.Consultation)
                .WithMany(consultation => consultation.ProductUsages)
                .HasForeignKey(usage => usage.ConsultationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(usage => usage.Product)
                .WithMany()
                .HasForeignKey(usage => usage.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Sale>(entity =>
        {
            entity.ToTable("Sales");
            entity.HasKey(sale => sale.Id);
            entity.Property(sale => sale.SoldAt).IsRequired();
            entity.Property(sale => sale.TotalAmount).HasColumnType("NUMERIC").IsRequired();
            entity.Property(sale => sale.IsActive).IsRequired();
            entity.Property(sale => sale.CreatedAtUtc).IsRequired();
            entity.HasIndex(sale => sale.ClientId);
            entity.HasIndex(sale => sale.SoldAt);
            entity.HasIndex(sale => sale.IsActive);
            entity.HasOne(sale => sale.Client)
                .WithMany()
                .HasForeignKey(sale => sale.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SaleLine>(entity =>
        {
            entity.ToTable("SaleLines");
            entity.HasKey(line => line.Id);
            entity.Property(line => line.Quantity).IsRequired();
            entity.Property(line => line.UnitPrice).HasColumnType("NUMERIC").IsRequired();
            entity.Property(line => line.LineTotal).HasColumnType("NUMERIC").IsRequired();
            entity.Property(line => line.CreatedAtUtc).IsRequired();
            entity.HasIndex(line => line.SaleId);
            entity.HasIndex(line => line.ProductId);
            entity.HasOne(line => line.Sale)
                .WithMany(sale => sale.Lines)
                .HasForeignKey(line => line.SaleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(line => line.Product)
                .WithMany()
                .HasForeignKey(line => line.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductType>(entity =>
        {
            entity.ToTable("ProductTypes");
            entity.HasKey(type => type.Id);
            entity.Property(type => type.Description).HasMaxLength(120).IsRequired();
            entity.Property(type => type.IsActive).IsRequired();
            entity.Property(type => type.CreatedAtUtc).IsRequired();
            entity.HasIndex(type => type.Description);
            entity.HasIndex(type => type.IsActive);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers");
            entity.HasKey(supplier => supplier.Id);
            entity.Property(supplier => supplier.Name).HasMaxLength(160).IsRequired();
            entity.Property(supplier => supplier.Phone).HasMaxLength(40);
            entity.Property(supplier => supplier.Email).HasMaxLength(160);
            entity.Property(supplier => supplier.Address).HasMaxLength(220);
            entity.Property(supplier => supplier.IsActive).IsRequired();
            entity.Property(supplier => supplier.CreatedAtUtc).IsRequired();
            entity.HasIndex(supplier => supplier.Name);
            entity.HasIndex(supplier => supplier.IsActive);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Description).HasMaxLength(180).IsRequired();
            entity.Property(product => product.CostPrice).HasColumnType("NUMERIC").IsRequired();
            entity.Property(product => product.SalePrice).HasColumnType("NUMERIC").IsRequired();
            entity.Property(product => product.CurrentStock).IsRequired();
            entity.Property(product => product.MinimumStock).IsRequired();
            entity.Property(product => product.IsActive).IsRequired();
            entity.Property(product => product.CreatedAtUtc).IsRequired();
            entity.HasIndex(product => product.Description);
            entity.HasIndex(product => product.ProductTypeId);
            entity.HasIndex(product => product.SupplierId);
            entity.HasIndex(product => product.IsActive);
            entity.HasIndex(product => new { product.CurrentStock, product.MinimumStock });
            entity.HasOne(product => product.ProductType)
                .WithMany(type => type.Products)
                .HasForeignKey(product => product.ProductTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(product => product.Supplier)
                .WithMany(supplier => supplier.Products)
                .HasForeignKey(product => product.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SeedRun>(entity =>
        {
            entity.ToTable("SeedRuns");
            entity.HasKey(seedRun => seedRun.Id);
            entity.Property(seedRun => seedRun.Key).HasMaxLength(120).IsRequired();
            entity.Property(seedRun => seedRun.CompletedAtUtc).IsRequired();
            entity.HasIndex(seedRun => seedRun.Key).IsUnique();
        });
    }
}

public sealed class DateOnlyConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateOnly?, string?>(
    value => value.HasValue ? value.Value.ToString("yyyy-MM-dd") : null,
    value => string.IsNullOrWhiteSpace(value) ? null : DateOnly.Parse(value));
