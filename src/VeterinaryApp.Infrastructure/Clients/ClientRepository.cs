using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Clients;

public sealed class ClientRepository(VeterinaryDbContext dbContext) : IClientRepository
{
    public async Task<IReadOnlyList<Client>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Clients.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(client =>
                client.FullName.Contains(normalized) ||
                (client.DocumentNumber != null && client.DocumentNumber.Contains(normalized)));
        }

        return await query.OrderBy(client => client.FullName).Take(100).ToListAsync(cancellationToken);
    }

    public Task<Client?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Clients.SingleOrDefaultAsync(client => client.Id == id, cancellationToken);

    public async Task SaveAsync(Client client, CancellationToken cancellationToken = default)
    {
        if (client.Id == 0)
        {
            dbContext.Clients.Add(client);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
