using VeterinaryApp.Application;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Appointments;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Tests;

public sealed class AppointmentServiceTests
{
    [Fact]
    public async Task SaveAsync_CreatesAppointmentWithoutConsultationData()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 7, FullName = "Ada Lovelace" }]);
        var pets = new InMemoryPetRepository([CreatePet(10, "Mora", 7, Species.DogId, Species.DogDescription)]);
        var appointments = new InMemoryAppointmentRepository([]);
        var users = new InMemoryUserRepository([CreateVeterinarian(3, "dr.house", "Dr. House")]);
        var service = CreateService(appointments, clients, pets, users, "Receptionist");

        var result = await service.SaveAsync(new SaveAppointmentRequest(null, 7, new DateTime(2026, 6, 20, 10, 0, 0), "Annual check", 3, AppointmentStatus.Scheduled, [10]));

        Assert.True(result.Succeeded);
        var saved = await appointments.GetByIdAsync(result.Value);
        Assert.NotNull(saved);
        Assert.Equal(7, saved!.ClientId);
        Assert.Equal(3, saved.AssignedDoctorUserId);
        Assert.Single(saved.AttendingPets);
    }

    [Fact]
    public async Task SaveAsync_RejectsForeignPet()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 7, FullName = "Ada Lovelace" }]);
        var pets = new InMemoryPetRepository([CreatePet(12, "Rex", 99, Species.DogId, Species.DogDescription)]);
        var users = new InMemoryUserRepository([CreateVeterinarian(3, "dr.house", "Dr. House")]);
        var service = CreateService(new InMemoryAppointmentRepository([]), clients, pets, users, "Receptionist");

        var result = await service.SaveAsync(new SaveAppointmentRequest(null, 7, new DateTime(2026, 6, 20, 10, 0, 0), "Annual check", 3, AppointmentStatus.Scheduled, [12]));

        Assert.False(result.Succeeded);
        Assert.Contains("pertenecer", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveAsync_RequiresActiveVeterinarian()
    {
        var clients = new InMemoryClientRepository([new Client { Id = 7, FullName = "Ada Lovelace" }]);
        var service = CreateService(new InMemoryAppointmentRepository([]), clients, new InMemoryPetRepository([]), new InMemoryUserRepository([]), "Receptionist");

        var result = await service.SaveAsync(new SaveAppointmentRequest(null, 7, new DateTime(2026, 6, 20, 10, 0, 0), "Annual check", null, AppointmentStatus.Scheduled, []));

        Assert.False(result.Succeeded);
        Assert.Contains("veterinario activo", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetAvailableSlotsAsync_ReturnsOnlyHourlySlotsInsideClinicWindow()
    {
        var doctor = CreateVeterinarian(3, "dr.house", "Dr. House");
        var appointments = new InMemoryAppointmentRepository([
            new Appointment
            {
                Id = 1,
                ClientId = 7,
                AssignedDoctorUserId = doctor.Id,
                ScheduledAt = new DateTime(2026, 6, 20, 10, 0, 0),
                Motive = "Booked",
                Status = AppointmentStatus.Scheduled
            }
        ]);

        var service = CreateService(appointments, new InMemoryClientRepository([]), new InMemoryPetRepository([]), new InMemoryUserRepository([doctor]), "Receptionist");

        var slots = await service.GetAvailableSlotsAsync(new DateOnly(2026, 6, 20), doctor.Id);

        Assert.Contains(new DateTime(2026, 6, 20, 8, 0, 0), slots);
        Assert.Contains(new DateTime(2026, 6, 20, 17, 0, 0), slots);
        Assert.DoesNotContain(new DateTime(2026, 6, 20, 10, 0, 0), slots);
        Assert.DoesNotContain(slots, slot => slot.Hour == 18 || slot.Minute != 0);
        Assert.Equal(9, slots.Count);
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(17, 30)]
    [InlineData(18, 0)]
    public async Task SaveAsync_RejectsOffScheduleTimes(int hour, int minute)
    {
        var clients = new InMemoryClientRepository([new Client { Id = 7, FullName = "Ada Lovelace" }]);
        var users = new InMemoryUserRepository([CreateVeterinarian(3, "dr.house", "Dr. House")]);
        var service = CreateService(new InMemoryAppointmentRepository([]), clients, new InMemoryPetRepository([]), users, "Receptionist");

        var result = await service.SaveAsync(new SaveAppointmentRequest(null, 7, new DateTime(2026, 6, 20, hour, minute, 0), "Annual check", 3, AppointmentStatus.Scheduled, []));

        Assert.False(result.Succeeded);
        Assert.Contains("08:00", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("17:00", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveAsync_RejectsSameVeterinarianCollision()
    {
        var doctor = CreateVeterinarian(3, "dr.house", "Dr. House");
        var clients = new InMemoryClientRepository([
            new Client { Id = 7, FullName = "Ada Lovelace" },
            new Client { Id = 8, FullName = "Grace Hopper" }
        ]);
        var appointments = new InMemoryAppointmentRepository([
            new Appointment
            {
                Id = 1,
                ClientId = 7,
                AssignedDoctorUserId = doctor.Id,
                ScheduledAt = new DateTime(2026, 6, 20, 10, 0, 0),
                Motive = "Existing",
                Status = AppointmentStatus.Scheduled
            }
        ]);
        var service = CreateService(appointments, clients, new InMemoryPetRepository([]), new InMemoryUserRepository([doctor]), "Receptionist");

        var result = await service.SaveAsync(new SaveAppointmentRequest(null, 8, new DateTime(2026, 6, 20, 10, 0, 0), "Collision", 3, AppointmentStatus.Scheduled, []));

        Assert.False(result.Succeeded);
        Assert.Contains("ya tiene un turno", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveAsync_AllowsEditingAppointmentWithoutConflictingWithItself()
    {
        var doctor = CreateVeterinarian(3, "dr.house", "Dr. House");
        var existing = new Appointment
        {
            Id = 5,
            ClientId = 7,
            AssignedDoctorUserId = doctor.Id,
            ScheduledAt = new DateTime(2026, 6, 20, 10, 0, 0),
            Motive = "Annual check",
            Status = AppointmentStatus.Scheduled
        };

        var clients = new InMemoryClientRepository([new Client { Id = 7, FullName = "Ada Lovelace" }]);
        var appointments = new InMemoryAppointmentRepository([existing]);
        var service = CreateService(appointments, clients, new InMemoryPetRepository([]), new InMemoryUserRepository([doctor]), "Receptionist");

        var result = await service.SaveAsync(new SaveAppointmentRequest(5, 7, new DateTime(2026, 6, 20, 10, 0, 0), "Updated motive", 3, AppointmentStatus.Scheduled, []));

        Assert.True(result.Succeeded);
        Assert.Equal("Updated motive", (await appointments.GetByIdAsync(5))!.Motive);
    }

    [Fact]
    public async Task ChangeStatusAsync_CompletesScheduledAppointment()
    {
        var appointment = new Appointment
        {
            Id = 5,
            ClientId = 7,
            Motive = "Annual check",
            ScheduledAt = new DateTime(2026, 6, 20, 10, 0, 0),
            AssignedDoctorUserId = 3,
            Status = AppointmentStatus.Scheduled
        };

        var appointments = new InMemoryAppointmentRepository([appointment]);
        var service = CreateService(appointments, new InMemoryClientRepository([]), new InMemoryPetRepository([]), new InMemoryUserRepository([]), "Veterinarian");

        var result = await service.ChangeStatusAsync(5, AppointmentStatus.Completed);

        Assert.True(result.Succeeded);
        Assert.Equal(AppointmentStatus.Completed, (await appointments.GetByIdAsync(5))!.Status);
    }

    [Fact]
    public async Task ChangeStatusAsync_BlocksCancelOnCompletedAppointment()
    {
        var appointment = new Appointment
        {
            Id = 6,
            ClientId = 7,
            Motive = "Annual check",
            ScheduledAt = new DateTime(2026, 6, 20, 10, 0, 0),
            AssignedDoctorUserId = 3,
            Status = AppointmentStatus.Completed
        };

        var appointments = new InMemoryAppointmentRepository([appointment]);
        var service = CreateService(appointments, new InMemoryClientRepository([]), new InMemoryPetRepository([]), new InMemoryUserRepository([]), "Veterinarian");

        var result = await service.ChangeStatusAsync(6, AppointmentStatus.Canceled);

        Assert.False(result.Succeeded);
        Assert.Contains("completado", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static AppointmentService CreateService(
        IAppointmentRepository appointments,
        IClientRepository clients,
        IPetRepository pets,
        IUserRepository users,
        string role) =>
        new(appointments, clients, pets, users, SignedIn(role), new PermissionService());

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

    private static Pet CreatePet(int id, string name, int clientId, int speciesId, string speciesDescription) =>
        new()
        {
            Id = id,
            Name = name,
            ClientId = clientId,
            SpeciesId = speciesId,
            SpeciesLookup = new Species { Id = speciesId, Description = speciesDescription, IsActive = true },
            LegacySpecies = speciesDescription
        };

    private sealed class TestSession : ICurrentSession
    {
        public CurrentUser? User { get; private set; }
        public bool IsAuthenticated => User is not null;
        public void SignIn(CurrentUser user) => User = user;
        public void SignOut() => User = null;
    }

    private sealed class InMemoryAppointmentRepository(List<Appointment> appointments) : IAppointmentRepository
    {
        public Task<IReadOnlyList<Appointment>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = appointments.Where(appointment =>
                string.IsNullOrWhiteSpace(term)
                || appointment.Motive.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (appointment.Client?.FullName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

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

        public Task<IReadOnlyList<DateTime>> GetBookedSlotsAsync(int veterinarianUserId, DateOnly day, int? excludingAppointmentId, CancellationToken cancellationToken = default)
        {
            var result = appointments
                .Where(appointment =>
                    appointment.AssignedDoctorUserId == veterinarianUserId
                    && appointment.Status != AppointmentStatus.Canceled
                    && DateOnly.FromDateTime(appointment.ScheduledAt) == day
                    && (!excludingAppointmentId.HasValue || appointment.Id != excludingAppointmentId.Value))
                .OrderBy(appointment => appointment.ScheduledAt)
                .Select(appointment => appointment.ScheduledAt)
                .ToList();

            return Task.FromResult<IReadOnlyList<DateTime>>(result);
        }

        public Task<bool> ExistsConflictAsync(int veterinarianUserId, DateTime scheduledAt, int? excludingAppointmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(appointments.Any(appointment =>
                appointment.AssignedDoctorUserId == veterinarianUserId
                && appointment.Status != AppointmentStatus.Canceled
                && appointment.ScheduledAt == scheduledAt
                && (!excludingAppointmentId.HasValue || appointment.Id != excludingAppointmentId.Value)));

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
            existing.ScheduledAt = appointment.ScheduledAt;
            existing.Motive = appointment.Motive;
            existing.AssignedDoctorUserId = appointment.AssignedDoctorUserId;
            existing.Status = appointment.Status;
            existing.AttendingPets = appointment.AttendingPets;
            return Task.CompletedTask;
        }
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
