namespace VeterinaryApp.Application.Users;

public sealed record UserSummary(int Id, string Username, string DisplayName, string Role, bool IsActive);

public sealed record UserDetails(int Id, string Username, string DisplayName, int RoleId, string Role, bool IsActive, bool IsRootAdmin);

public sealed record RoleLookupItem(int Id, string Name, string Description);

public sealed record SaveUserRequest(int? Id, string Username, string DisplayName, int RoleId, string? Password, bool IsActive);
