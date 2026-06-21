using VeterinaryApp.Domain.Clients;

namespace VeterinaryApp.Application.Abstractions;

public interface IClientRepository
{
    Task<IReadOnlyList<Client>> SearchAsync(string? term, CancellationToken cancellationToken = default);
    Task<Client?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task SaveAsync(Client client, CancellationToken cancellationToken = default);
}
