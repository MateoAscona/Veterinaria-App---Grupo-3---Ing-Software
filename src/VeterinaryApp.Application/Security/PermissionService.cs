using VeterinaryApp.Application.Auth;

namespace VeterinaryApp.Application.Security;

public static class Features
{
    public const string Dashboard = nameof(Dashboard);
    public const string Administration = nameof(Administration);
    public const string UserAdministration = nameof(UserAdministration);
    public const string Clients = nameof(Clients);
    public const string Pets = nameof(Pets);
    public const string Appointments = nameof(Appointments);
    public const string Consultations = nameof(Consultations);
    public const string Sales = nameof(Sales);
    public const string Products = nameof(Products);
}

public interface IPermissionService
{
    bool CanAccess(string role, string feature);
    bool CanManageUsers(CurrentUser? user);
    bool CanMutateClients(string role);
    bool CanMutatePets(string role);
    bool CanMutateAppointments(string role);
    bool CanMutateConsultations(string role);
    bool CanMutateSales(string role);
    bool CanMutateProducts(string role);
    IReadOnlyCollection<string> GetAccessibleFeatures(string role);
}

public sealed class PermissionService : IPermissionService
{
    private static readonly IReadOnlyDictionary<string, string[]> Permissions = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["Admin"] = [Features.Dashboard, Features.Administration, Features.UserAdministration, Features.Clients, Features.Pets, Features.Appointments, Features.Consultations, Features.Sales, Features.Products],
        ["Receptionist"] = [Features.Dashboard, Features.Administration, Features.Clients, Features.Pets, Features.Appointments, Features.Sales],
        ["Veterinarian"] = [Features.Dashboard, Features.Clients, Features.Pets, Features.Appointments, Features.Consultations, Features.Sales],
        ["ReadOnly"] = [Features.Dashboard, Features.Clients, Features.Pets, Features.Appointments, Features.Consultations, Features.Sales, Features.Products]
    };

    public bool CanAccess(string role, string feature) =>
        Permissions.TryGetValue(role, out var features) && features.Contains(feature, StringComparer.OrdinalIgnoreCase);

    public bool CanManageUsers(CurrentUser? user) =>
        user is not null
        && user.Username.Equals("admin", StringComparison.OrdinalIgnoreCase)
        && user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

    public bool CanMutateClients(string role) => CanAccess(role, Features.Clients) && !IsReadOnly(role);

    public bool CanMutatePets(string role) => CanAccess(role, Features.Pets) && !IsReadOnly(role);

    public bool CanMutateAppointments(string role) => CanAccess(role, Features.Appointments) && !IsReadOnly(role);

    public bool CanMutateConsultations(string role) => CanAccess(role, Features.Consultations) && !IsReadOnly(role);

    public bool CanMutateSales(string role) =>
        role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
        || role.Equals("Receptionist", StringComparison.OrdinalIgnoreCase);

    public bool CanMutateProducts(string role) => CanAccess(role, Features.Products) && role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> GetAccessibleFeatures(string role) =>
        Permissions.TryGetValue(role, out var features) ? features : Array.Empty<string>();

    private static bool IsReadOnly(string role) => role.Equals("ReadOnly", StringComparison.OrdinalIgnoreCase);
}
