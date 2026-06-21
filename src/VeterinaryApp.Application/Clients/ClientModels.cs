namespace VeterinaryApp.Application.Clients;

public sealed record ClientSummary(int Id, string FullName, string? DocumentNumber, string? Phone, string? Email, bool IsActive);

public sealed record ClientDetails(int Id, string FullName, string? DocumentNumber, string? Phone, string? Email, string? Address, string? Notes, bool IsActive);

public sealed record SaveClientRequest(int? Id, string FullName, string? DocumentNumber, string? Phone, string? Email, string? Address, string? Notes, bool IsActive = true);
