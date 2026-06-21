using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Users;

public sealed class UserAdministrationService(
    IUserRepository users,
    ICurrentSession session,
    IPermissionService permissions,
    IPasswordHasher passwordHasher)
{
    private const string RootAdminUsername = "admin";

    public async Task<IReadOnlyList<UserSummary>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        if (!permissions.CanManageUsers(session.User))
        {
            return [];
        }

        var results = await users.SearchAsync(term, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<UserDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!permissions.CanManageUsers(session.User) || id <= 0)
        {
            return null;
        }

        var user = await users.GetByIdAsync(id, cancellationToken);
        return user is null ? null : ToDetails(user);
    }

    public async Task<IReadOnlyList<RoleLookupItem>> ListRolesAsync(CancellationToken cancellationToken = default)
    {
        if (!permissions.CanManageUsers(session.User))
        {
            return [];
        }

        var roles = await users.ListRolesAsync(cancellationToken);
        return roles
            .OrderBy(role => role.Id)
            .Select(role => new RoleLookupItem(role.Id, role.Name.ToString(), role.Description))
            .ToList();
    }

    public async Task<SaveResult<int>> SaveAsync(SaveUserRequest request, CancellationToken cancellationToken = default)
    {
        if (!permissions.CanManageUsers(session.User))
        {
            return SaveResult<int>.Failure("Solo el usuario administrador raíz puede administrar usuarios.");
        }

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return SaveResult<int>.Failure("El nombre de usuario es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(request.DisplayName))
        {
            return SaveResult<int>.Failure("El nombre para mostrar es obligatorio.");
        }

        var availableRoles = await users.ListRolesAsync(cancellationToken);
        var selectedRole = availableRoles.SingleOrDefault(role => role.Id == request.RoleId);
        if (request.RoleId <= 0 || selectedRole is null)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar un rol válido.");
        }

        var normalizedUsername = request.Username.Trim();
        var normalizedDisplayName = request.DisplayName.Trim();
        var normalizedPassword = NormalizePassword(request.Password);
        var duplicateUser = await users.FindByUsernameAsync(normalizedUsername, cancellationToken);
        if (duplicateUser is not null && duplicateUser.Id != request.Id.GetValueOrDefault())
        {
            return SaveResult<int>.Failure("Ya existe un usuario con ese nombre de usuario.");
        }

        var isCreate = request.Id is not > 0;
        if (isCreate && normalizedPassword is null)
        {
            return SaveResult<int>.Failure("La contraseña es obligatoria al crear un usuario.");
        }

        var user = new AppUser
        {
            Username = normalizedUsername,
            DisplayName = normalizedDisplayName,
            PasswordHash = string.Empty,
            RoleId = selectedRole.Id,
            Role = selectedRole,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        string? previousDisplayName = null;
        if (!isCreate)
        {
            user = await users.GetByIdAsync(request.Id!.Value, cancellationToken) ?? user;
            if (user.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró el usuario.");
            }

            previousDisplayName = user.DisplayName;
            if (IsRootAdmin(user))
            {
                if (!normalizedUsername.Equals(RootAdminUsername, StringComparison.OrdinalIgnoreCase))
                {
                    return SaveResult<int>.Failure("La cuenta admin no puede cambiar su nombre de usuario.");
                }

                if (!request.IsActive)
                {
                    return SaveResult<int>.Failure("La cuenta admin no puede desactivarse.");
                }

                if (selectedRole.Name != RoleName.Admin)
                {
                    return SaveResult<int>.Failure("La cuenta admin no puede perder el rol Admin.");
                }
            }
        }

        user.Username = normalizedUsername;
        user.DisplayName = normalizedDisplayName;
        user.RoleId = selectedRole.Id;
        user.Role = selectedRole;
        user.IsActive = request.IsActive;

        if (normalizedPassword is not null)
        {
            user.PasswordHash = passwordHasher.HashPassword(normalizedPassword);
        }

        await users.SaveAsync(user, cancellationToken);

        if (ShouldRefreshCurrentSession(user, previousDisplayName))
        {
            session.SignIn(new CurrentUser(user.Id, user.Username, user.DisplayName, selectedRole.Name.ToString()));
        }

        return SaveResult<int>.Success(user.Id);
    }

    private bool ShouldRefreshCurrentSession(AppUser user, string? previousDisplayName) =>
        permissions.CanManageUsers(session.User)
        && session.User?.Id == user.Id
        && previousDisplayName is not null
        && !string.Equals(previousDisplayName, user.DisplayName, StringComparison.Ordinal);

    private static UserSummary ToSummary(AppUser user) =>
        new(user.Id, user.Username, user.DisplayName, user.Role?.Name.ToString() ?? string.Empty, user.IsActive);

    private static UserDetails ToDetails(AppUser user) =>
        new(user.Id, user.Username, user.DisplayName, user.RoleId, user.Role?.Name.ToString() ?? string.Empty, user.IsActive, IsRootAdmin(user));

    private static bool IsRootAdmin(AppUser user) =>
        user.Username.Equals(RootAdminUsername, StringComparison.OrdinalIgnoreCase);

    private static string? NormalizePassword(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
