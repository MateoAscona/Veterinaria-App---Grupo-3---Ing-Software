using VeterinaryApp.Domain.Appointments;

namespace VeterinaryApp.Application.Consultations;

public sealed record ConsultationSummary(int Id, DateTime PerformedAt, string PetName, string ClientName, string VeterinarianName, decimal Fee, int? AppointmentId);

public sealed record ConsultationVeterinarianOption(int Id, string DisplayName);

public sealed record ConsultationAppointmentCandidate(int Id, DateTime ScheduledAt, string ClientName, string Motive, AppointmentStatus Status, string? AssignedDoctorName);

public sealed record ConsultationProductUsageItem(int ProductId, string ProductDescription, int Quantity, bool ProductIsActive);

public sealed record SaveConsultationProductUsage(int ProductId, int Quantity);

public sealed record ConsultationDetails(
    int Id,
    int PetId,
    string PetName,
    string ClientName,
    int? AppointmentId,
    DateTime? AppointmentScheduledAt,
    string? AppointmentMotive,
    int VeterinarianUserId,
    string VeterinarianName,
    DateTime PerformedAt,
    string Symptoms,
    string? Diagnosis,
    string? Treatment,
    string? Observations,
    decimal Fee,
    IReadOnlyList<ConsultationProductUsageItem> ProductUsages);

public sealed record SaveConsultationRequest(
    int? Id,
    int PetId,
    int? AppointmentId,
    int VeterinarianUserId,
    DateTime PerformedAt,
    string Symptoms,
    string? Diagnosis,
    string? Treatment,
    string? Observations,
    decimal Fee,
    IReadOnlyList<SaveConsultationProductUsage> ProductUsages);
