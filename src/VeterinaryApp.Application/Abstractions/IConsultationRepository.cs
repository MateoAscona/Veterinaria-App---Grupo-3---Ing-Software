using VeterinaryApp.Domain.Consultations;

namespace VeterinaryApp.Application.Abstractions;

public interface IConsultationRepository
{
    Task<IReadOnlyList<Consultation>> SearchAsync(string? term, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Consultation>> ListByPetAsync(int petId, CancellationToken cancellationToken = default);
    Task<Consultation?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task SaveAsync(Consultation consultation, CancellationToken cancellationToken = default);
    Task SaveWithProductUsageAsync(
        Consultation consultation,
        IReadOnlyList<ConsultationProductUsage> productUsages,
        IReadOnlyDictionary<int, int> stockDeltas,
        CancellationToken cancellationToken = default);
}
