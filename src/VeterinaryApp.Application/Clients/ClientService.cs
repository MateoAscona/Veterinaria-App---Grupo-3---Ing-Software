using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Clients;

namespace VeterinaryApp.Application.Clients;

public sealed class ClientService(IClientRepository clients, ICurrentSession session, IPermissionService permissions)
{
    public async Task<IReadOnlyList<ClientSummary>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var results = await clients.SearchAsync(term, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<ClientDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var client = await clients.GetByIdAsync(id, cancellationToken);
        return client is null ? null : ToDetails(client);
    }

    public async Task<SaveResult<int>> SaveAsync(SaveClientRequest request, CancellationToken cancellationToken = default)
    {
        var role = session.User?.Role;
        if (role is null || !permissions.CanMutateClients(role))
        {
            return SaveResult<int>.Failure("El usuario actual no puede guardar clientes.");
        }

        if (string.IsNullOrWhiteSpace(request.FullName))
        {
            return SaveResult<int>.Failure("El nombre completo del cliente es obligatorio.");
        }

        var client = new Client { FullName = request.FullName.Trim() };
        if (request.Id is > 0)
        {
            var existingClient = await clients.GetByIdAsync(request.Id.GetValueOrDefault(), cancellationToken);
            if (existingClient is null)
            {
                return SaveResult<int>.Failure("No se encontró el cliente.");
            }

            client = existingClient;
        }

        client.FullName = request.FullName.Trim();
        client.DocumentNumber = Normalize(request.DocumentNumber);
        client.Phone = Normalize(request.Phone);
        client.Email = Normalize(request.Email);
        client.Address = Normalize(request.Address);
        client.Notes = Normalize(request.Notes);
        client.IsActive = request.IsActive;

        await clients.SaveAsync(client, cancellationToken);
        return SaveResult<int>.Success(client.Id);
    }

    private static ClientSummary ToSummary(Client client) =>
        new(client.Id, client.FullName, client.DocumentNumber, client.Phone, client.Email, client.IsActive);

    private static ClientDetails ToDetails(Client client) =>
        new(client.Id, client.FullName, client.DocumentNumber, client.Phone, client.Email, client.Address, client.Notes, client.IsActive);

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}





