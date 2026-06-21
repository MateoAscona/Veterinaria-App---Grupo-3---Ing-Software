using VeterinaryApp.Domain.Appointments;

namespace VeterinaryApp.Application.Abstractions;

public interface IAppointmentRepository
{
    Task<IReadOnlyList<Appointment>> SearchAsync(string? term, CancellationToken cancellationToken = default);
    Task<Appointment?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Appointment>> GetConsultationCandidatesAsync(int petId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DateTime>> GetBookedSlotsAsync(int veterinarianUserId, DateOnly day, int? excludingAppointmentId, CancellationToken cancellationToken = default);
    Task<bool> ExistsConflictAsync(int veterinarianUserId, DateTime scheduledAt, int? excludingAppointmentId, CancellationToken cancellationToken = default);
    Task SaveAsync(Appointment appointment, CancellationToken cancellationToken = default);
}
