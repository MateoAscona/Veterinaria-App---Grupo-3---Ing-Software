using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Abstractions;

public interface IUserRepository
{
    Task<AppUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<AppUser?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUser>> GetActiveVeterinariansAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUser>> SearchAsync(string? term, CancellationToken cancellationToken = default) =>
        Task.FromException<IReadOnlyList<AppUser>>(new NotSupportedException("User administration search persistence is not implemented yet."));

    Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<IReadOnlyList<Role>>(new NotSupportedException("User administration role persistence is not implemented yet."));

    Task SaveAsync(AppUser user, CancellationToken cancellationToken = default) =>
        Task.FromException(new NotSupportedException("User administration save persistence is not implemented yet."));
}
