using VeterinaryApp.Domain.Appointments;

namespace VeterinaryApp.Application.Appointments;

public sealed record AppointmentSummary(int Id, DateTime ScheduledAt, string ClientName, string Motive, AppointmentStatus Status, string? AssignedDoctorName, int AttendingPetCount);

public sealed record AppointmentAttendingPet(int PetId, string PetName);

public sealed record AppointmentDoctorOption(int Id, string DisplayName);

public sealed record AppointmentDetails(int Id, int ClientId, string ClientName, DateTime ScheduledAt, string Motive, int? AssignedDoctorUserId, string? AssignedDoctorName, AppointmentStatus Status, IReadOnlyList<AppointmentAttendingPet> AttendingPets);

public sealed record SaveAppointmentRequest(int? Id, int ClientId, DateTime ScheduledAt, string Motive, int? AssignedDoctorUserId, AppointmentStatus Status, IReadOnlyCollection<int> AttendingPetIds);
