using System.ComponentModel.DataAnnotations;

namespace VeterinaryApp.Domain.Users;

public sealed class AppUser
{
    public int Id { get; set; }

    [MaxLength(80)]
    public required string Username { get; set; }

    [MaxLength(160)]
    public required string DisplayName { get; set; }

    public required string PasswordHash { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public int RoleId { get; set; }

    public Role? Role { get; set; }
}
