using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Users;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Users;

public sealed class UserRepository(VeterinaryDbContext dbContext) : IUserRepository
{
    public Task<AppUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Users)
            .SingleOrDefaultAsync(user => user.Username == username, cancellationToken);

    public Task<AppUser?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Users)
            .SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AppUser>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var query = BuildAggregateQuery(dbContext.Users.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(user =>
                user.Username.Contains(normalized) ||
                user.DisplayName.Contains(normalized));
        }

        return await query
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Username)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Roles
            .AsNoTracking()
            .OrderBy(role => role.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AppUser>> GetActiveVeterinariansAsync(CancellationToken cancellationToken = default) =>
        await BuildAggregateQuery(dbContext.Users.AsNoTracking())
            .Where(user => user.IsActive && user.Role != null && user.Role.Name == RoleName.Veterinarian)
            .OrderBy(user => user.DisplayName)
            .ToListAsync(cancellationToken);

    public async Task SaveAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        var role = await dbContext.Roles.SingleOrDefaultAsync(current => current.Id == user.RoleId, cancellationToken)
            ?? throw new InvalidOperationException($"Role {user.RoleId} was not found.");

        if (user.Id == 0)
        {
            var persisted = new AppUser
            {
                Username = user.Username,
                DisplayName = user.DisplayName,
                PasswordHash = user.PasswordHash,
                IsActive = user.IsActive,
                CreatedAtUtc = user.CreatedAtUtc,
                RoleId = role.Id,
                Role = role
            };

            dbContext.Users.Add(persisted);
            await dbContext.SaveChangesAsync(cancellationToken);

            user.Id = persisted.Id;
            user.CreatedAtUtc = persisted.CreatedAtUtc;
            user.Role = role;
            return;
        }

        var persistedUser = await BuildAggregateQuery(dbContext.Users)
            .SingleOrDefaultAsync(current => current.Id == user.Id, cancellationToken)
            ?? throw new InvalidOperationException($"User {user.Id} was not found.");

        persistedUser.Username = user.Username;
        persistedUser.DisplayName = user.DisplayName;
        persistedUser.PasswordHash = user.PasswordHash;
        persistedUser.IsActive = user.IsActive;
        persistedUser.RoleId = role.Id;
        persistedUser.Role = role;

        await dbContext.SaveChangesAsync(cancellationToken);

        user.CreatedAtUtc = persistedUser.CreatedAtUtc;
        user.Role = role;
    }

    private static IQueryable<AppUser> BuildAggregateQuery(IQueryable<AppUser> query) =>
        query.Include(user => user.Role);
}
