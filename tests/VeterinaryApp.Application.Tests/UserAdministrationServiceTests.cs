using VeterinaryApp.Application;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Application.Users;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Tests;

public sealed class UserAdministrationServiceTests
{
    [Fact]
    public async Task SaveAsync_NonRootAdmin_DeniesAccess()
    {
        var repository = new InMemoryUserRepository([], SeedRoles());
        var session = SignedIn(7, "manager", "Manager", "Admin");
        var service = CreateService(repository, session);

        var result = await service.SaveAsync(new SaveUserRequest(null, "nuevo", "Nuevo Usuario", (int)RoleName.Receptionist, "Password123!", true));

        Assert.False(result.Succeeded);
        Assert.Contains("administrador raíz", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Users);
    }

    [Fact]
    public async Task SaveAsync_DuplicateUsername_ReturnsValidationError()
    {
        var repository = new InMemoryUserRepository(
            [CreateUser(2, "maria", "María", RoleName.Receptionist, "hash:maria")],
            SeedRoles());
        var service = CreateService(repository, RootSession());

        var result = await service.SaveAsync(new SaveUserRequest(null, "Maria", "Otra María", (int)RoleName.Veterinarian, "Password123!", true));

        Assert.False(result.Succeeded);
        Assert.Contains("ya existe", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Single(repository.Users);
    }

    [Fact]
    public async Task SaveAsync_CreateRequest_PersistsUserWithHashedPassword()
    {
        var repository = new InMemoryUserRepository([], SeedRoles());
        var service = CreateService(repository, RootSession());

        var result = await service.SaveAsync(new SaveUserRequest(null, " julia ", " Julia Alvarez ", (int)RoleName.Veterinarian, "Password123!", true));

        Assert.True(result.Succeeded);
        var saved = Assert.Single(repository.Users);
        Assert.Equal("julia", saved.Username);
        Assert.Equal("Julia Alvarez", saved.DisplayName);
        Assert.Equal((int)RoleName.Veterinarian, saved.RoleId);
        Assert.Equal("hash:Password123!", saved.PasswordHash);
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task SaveAsync_EditWithBlankPassword_KeepsExistingHash()
    {
        var user = CreateUser(5, "julia", "Julia", RoleName.Receptionist, "hash:existing");
        var repository = new InMemoryUserRepository([user], SeedRoles());
        var service = CreateService(repository, RootSession());

        var result = await service.SaveAsync(new SaveUserRequest(5, "julia", "Julia Actualizada", (int)RoleName.ReadOnly, "   ", true));

        Assert.True(result.Succeeded);
        Assert.Equal("hash:existing", user.PasswordHash);
        Assert.Equal("Julia Actualizada", user.DisplayName);
        Assert.Equal((int)RoleName.ReadOnly, user.RoleId);
    }

    [Fact]
    public async Task SaveAsync_RootDeactivationRequest_IsRejected()
    {
        var root = CreateUser(1, "admin", "Administrador", RoleName.Admin, "hash:admin");
        var repository = new InMemoryUserRepository([root], SeedRoles());
        var service = CreateService(repository, RootSession());

        var result = await service.SaveAsync(new SaveUserRequest(1, "admin", "Administrador", (int)RoleName.Admin, null, false));

        Assert.False(result.Succeeded);
        Assert.Contains("no puede desactivarse", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.True(root.IsActive);
    }

    [Fact]
    public async Task SaveAsync_RootRoleDowngradeRequest_IsRejected()
    {
        var root = CreateUser(1, "admin", "Administrador", RoleName.Admin, "hash:admin");
        var repository = new InMemoryUserRepository([root], SeedRoles());
        var service = CreateService(repository, RootSession());

        var result = await service.SaveAsync(new SaveUserRequest(1, "admin", "Administrador", (int)RoleName.ReadOnly, null, true));

        Assert.False(result.Succeeded);
        Assert.Contains("rol admin", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal((int)RoleName.Admin, root.RoleId);
    }

    [Fact]
    public async Task SaveAsync_RootSelfDisplayNameChange_RefreshesCurrentSession()
    {
        var root = CreateUser(1, "admin", "Administrador", RoleName.Admin, "hash:admin");
        var repository = new InMemoryUserRepository([root], SeedRoles());
        var session = RootSession();
        var service = CreateService(repository, session);

        var result = await service.SaveAsync(new SaveUserRequest(1, "admin", "Administradora General", (int)RoleName.Admin, null, true));

        Assert.True(result.Succeeded);
        Assert.Equal("Administradora General", session.User?.DisplayName);
        Assert.Equal(2, session.SignInCount);
    }

    private static UserAdministrationService CreateService(InMemoryUserRepository repository, TestSession session) =>
        new(repository, session, new PermissionService(), new TestPasswordHasher());

    private static TestSession RootSession() => SignedIn(1, "admin", "Administrador", "Admin");

    private static TestSession SignedIn(int id, string username, string displayName, string role)
    {
        var session = new TestSession();
        session.SignIn(new CurrentUser(id, username, displayName, role));
        return session;
    }

    private static List<Role> SeedRoles() =>
    [
        new() { Id = (int)RoleName.Admin, Name = RoleName.Admin, Description = "Admin" },
        new() { Id = (int)RoleName.Receptionist, Name = RoleName.Receptionist, Description = "Reception" },
        new() { Id = (int)RoleName.Veterinarian, Name = RoleName.Veterinarian, Description = "Veterinarian" },
        new() { Id = (int)RoleName.ReadOnly, Name = RoleName.ReadOnly, Description = "ReadOnly" }
    ];

    private static AppUser CreateUser(int id, string username, string displayName, RoleName roleName, string passwordHash, bool isActive = true) =>
        new()
        {
            Id = id,
            Username = username,
            DisplayName = displayName,
            PasswordHash = passwordHash,
            RoleId = (int)roleName,
            Role = new Role { Id = (int)roleName, Name = roleName, Description = roleName.ToString() },
            IsActive = isActive,
            CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

    private sealed class TestPasswordHasher : IPasswordHasher
    {
        public string HashPassword(string password) => $"hash:{password}";
        public bool Verify(string password, string encodedHash) => encodedHash == $"hash:{password}";
    }

    private sealed class TestSession : ICurrentSession
    {
        public CurrentUser? User { get; private set; }
        public bool IsAuthenticated => User is not null;
        public int SignInCount { get; private set; }

        public void SignIn(CurrentUser user)
        {
            User = user;
            SignInCount++;
        }

        public void SignOut() => User = null;
    }

    private sealed class InMemoryUserRepository(List<AppUser> users, List<Role> roles) : IUserRepository
    {
        public List<AppUser> Users { get; } = users;
        public List<Role> Roles { get; } = roles;

        public Task<AppUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.SingleOrDefault(user => user.Username.Equals(username, StringComparison.OrdinalIgnoreCase)));

        public Task<AppUser?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.SingleOrDefault(user => user.Id == id));

        public Task<IReadOnlyList<AppUser>> GetActiveVeterinariansAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AppUser>>(Users.Where(user => user.IsActive && user.Role?.Name == RoleName.Veterinarian).ToList());

        public Task<IReadOnlyList<AppUser>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            IEnumerable<AppUser> query = Users;
            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(user => user.Username.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || user.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return Task.FromResult<IReadOnlyList<AppUser>>(query.OrderBy(user => user.DisplayName, StringComparer.OrdinalIgnoreCase).ToList());
        }

        public Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Role>>(Roles.OrderBy(role => role.Id).ToList());

        public Task SaveAsync(AppUser user, CancellationToken cancellationToken = default)
        {
            user.Role = Roles.Single(role => role.Id == user.RoleId);
            if (user.Id == 0)
            {
                user.Id = Users.Count == 0 ? 1 : Users.Max(existing => existing.Id) + 1;
                Users.Add(user);
            }

            return Task.CompletedTask;
        }
    }
}
