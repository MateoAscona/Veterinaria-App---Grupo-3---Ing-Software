using System.ComponentModel.DataAnnotations;

namespace VeterinaryApp.Domain.Products;

public sealed class Supplier
{
    public int Id { get; set; }

    [MaxLength(160)]
    public required string Name { get; set; }

    [MaxLength(40)]
    public string? Phone { get; set; }

    [MaxLength(160)]
    public string? Email { get; set; }

    [MaxLength(220)]
    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
