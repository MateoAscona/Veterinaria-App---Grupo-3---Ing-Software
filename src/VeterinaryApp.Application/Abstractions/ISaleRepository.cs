using VeterinaryApp.Domain.Sales;

namespace VeterinaryApp.Application.Abstractions;

public interface ISaleRepository
{
    Task<IReadOnlyList<Sale>> SearchAsync(string? term, CancellationToken cancellationToken = default);
    Task<Sale?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task SaveAsync(
        Sale sale,
        IReadOnlyList<SaleLine> lines,
        IReadOnlyDictionary<int, int> stockDeltas,
        CancellationToken cancellationToken = default);
    Task SoftDeleteAsync(int saleId, CancellationToken cancellationToken = default);
}
