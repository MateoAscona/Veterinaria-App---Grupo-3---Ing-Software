using System.ComponentModel.DataAnnotations;

namespace VeterinaryApp.Domain.Products;

public sealed class ProductType
{
    public int Id { get; set; }

    [MaxLength(120)]
    public required string Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
