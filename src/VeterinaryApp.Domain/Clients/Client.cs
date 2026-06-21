using System.ComponentModel.DataAnnotations;
using VeterinaryApp.Domain.Pets;

namespace VeterinaryApp.Domain.Clients;

public sealed class Client
{
    public int Id { get; set; }

    [MaxLength(120)]
    public required string FullName { get; set; }

    [MaxLength(40)]
    public string? DocumentNumber { get; set; }

    [MaxLength(40)]
    public string? Phone { get; set; }

    [MaxLength(160)]
    public string? Email { get; set; }

    [MaxLength(220)]
    public string? Address { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Pet> Pets { get; set; } = new List<Pet>();
}
