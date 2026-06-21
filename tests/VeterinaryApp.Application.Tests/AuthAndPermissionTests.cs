using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Infrastructure.Auth;
using VeterinaryApp.Infrastructure.Persistence;
using VeterinaryApp.Infrastructure.Users;
using Microsoft.EntityFrameworkCore;

namespace VeterinaryApp.Application.Tests;

public sealed class AuthAndPermissionTests
{
    [Fact]
    public async Task LoginAsync_WithSeededAdminCredentials_AuthenticatesSession()
    {
        await using var dbContext = CreateContext();
        var hasher = new Pbkdf2PasswordHasher();
        await new SeedData(hasher).SeedAsync(dbContext);
        var session = new CurrentSession();
        var service = new AuthService(new UserRepository(dbContext), hasher, session);

        var result = await service.LoginAsync(SeedData.AdminUsername, SeedData.AdminPassword);

        Assert.True(result.Succeeded);
        Assert.True(session.IsAuthenticated);
        Assert.Equal("Admin", result.User?.Role);
    }

    [Theory]
    [InlineData(SeedData.ReceptionDemoUsername, "Receptionist")]
    [InlineData(SeedData.VeterinarianVegaUsername, "Veterinarian")]
    [InlineData(SeedData.ReadOnlyDemoUsername, "ReadOnly")]
    public async Task LoginAsync_WithSeededDemoCredentials_AuthenticatesSession(string username, string expectedRole)
    {
        await using var dbContext = CreateContext();
        var hasher = new Pbkdf2PasswordHasher();
        await new SeedData(hasher).SeedAsync(dbContext);
        var session = new CurrentSession();
        var service = new AuthService(new UserRepository(dbContext), hasher, session);

        var result = await service.LoginAsync(username, SeedData.DemoPassword);

        Assert.True(result.Succeeded);
        Assert.True(session.IsAuthenticated);
        Assert.Equal(username, result.User?.Username);
        Assert.Equal(expectedRole, result.User?.Role);
    }

    [Fact]
    public async Task LoginAsync_WithManualDataStillAuthenticatesSeededDemoUserOnce()
    {
        await using var dbContext = CreateContext();
        dbContext.Clients.Add(new VeterinaryApp.Domain.Clients.Client { FullName = "Manual Client", DocumentNumber = "77777777" });
        await dbContext.SaveChangesAsync();

        var hasher = new Pbkdf2PasswordHasher();
        await new SeedData(hasher).SeedAsync(dbContext);
        await new SeedData(hasher).SeedAsync(dbContext);

        var session = new CurrentSession();
        var service = new AuthService(new UserRepository(dbContext), hasher, session);
        var result = await service.LoginAsync(SeedData.ReceptionDemoUsername, SeedData.DemoPassword);

        Assert.True(result.Succeeded);
        Assert.Equal(1, await dbContext.Users.CountAsync(user => user.Username == SeedData.ReceptionDemoUsername));
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_RejectsCredentials()
    {
        await using var dbContext = CreateContext();
        var hasher = new Pbkdf2PasswordHasher();
        await new SeedData(hasher).SeedAsync(dbContext);
        var session = new CurrentSession();
        var service = new AuthService(new UserRepository(dbContext), hasher, session);

        var result = await service.LoginAsync(SeedData.AdminUsername, "wrong-password");

        Assert.False(result.Succeeded);
        Assert.False(session.IsAuthenticated);
    }

    [Fact]
    public void PermissionService_FiltersRoleFeatures()
    {
        var permissions = new PermissionService();

        Assert.True(permissions.CanAccess("Admin", Features.Administration));
        Assert.True(permissions.CanAccess("Admin", Features.UserAdministration));
        Assert.True(permissions.CanAccess("Receptionist", Features.Administration));
        Assert.True(permissions.CanAccess("Receptionist", Features.Appointments));
        Assert.True(permissions.CanAccess("Receptionist", Features.Sales));
        Assert.True(permissions.CanAccess("Veterinarian", Features.Sales));
        Assert.True(permissions.CanAccess("ReadOnly", Features.Sales));
        Assert.False(permissions.CanAccess("Veterinarian", Features.Administration));
        Assert.False(permissions.CanAccess("ReadOnly", Features.Administration));
        Assert.False(permissions.CanAccess("Receptionist", Features.UserAdministration));
        Assert.False(permissions.CanAccess("ReadOnly", Features.UserAdministration));
        Assert.DoesNotContain("Reports", permissions.GetAccessibleFeatures("Admin"));
        Assert.DoesNotContain("Reports", permissions.GetAccessibleFeatures("Receptionist"));
    }

    [Fact]
    public void PermissionService_ControlsAppointmentMutationByRole()
    {
        var permissions = new PermissionService();

        Assert.True(permissions.CanMutateAppointments("Receptionist"));
        Assert.True(permissions.CanMutateAppointments("Veterinarian"));
        Assert.False(permissions.CanMutateAppointments("ReadOnly"));
    }

    [Fact]
    public void PermissionService_ControlsConsultationMutationByRole()
    {
        var permissions = new PermissionService();

        Assert.True(permissions.CanMutateConsultations("Admin"));
        Assert.True(permissions.CanMutateConsultations("Veterinarian"));
        Assert.False(permissions.CanMutateConsultations("Receptionist"));
        Assert.False(permissions.CanMutateConsultations("ReadOnly"));
    }

    [Fact]
    public void PermissionService_ControlsSaleMutationByRole()
    {
        var permissions = new PermissionService();

        Assert.True(permissions.CanMutateSales("Admin"));
        Assert.True(permissions.CanMutateSales("Receptionist"));
        Assert.False(permissions.CanMutateSales("Veterinarian"));
        Assert.False(permissions.CanMutateSales("ReadOnly"));
    }

    [Fact]
    public void PermissionService_OnlyAllowsRootAdminToManageUsers()
    {
        var permissions = new PermissionService();

        Assert.True(permissions.CanManageUsers(new CurrentUser(1, "admin", "Administrador", "Admin")));
        Assert.True(permissions.CanManageUsers(new CurrentUser(1, "ADMIN", "Administrador", "admin")));
        Assert.False(permissions.CanManageUsers(null));
        Assert.False(permissions.CanManageUsers(new CurrentUser(2, "admin", "Administrador", "Receptionist")));
        Assert.False(permissions.CanManageUsers(new CurrentUser(3, "other.admin", "Administrador", "Admin")));
    }

    private static VeterinaryDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<VeterinaryDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        var context = new VeterinaryDbContext(options);
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        return context;
    }
}
