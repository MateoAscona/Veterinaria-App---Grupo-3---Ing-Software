using System.ComponentModel.DataAnnotations;

namespace VeterinaryApp.Domain.Products;

public sealed class Product
{
    public int Id { get; set; }

    [MaxLength(180)]
    public required string Description { get; set; }

    public int ProductTypeId { get; set; }
    public ProductType? ProductType { get; set; }

    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public decimal CostPrice { get; set; }
    public decimal SalePrice { get; set; }
    public int CurrentStock { get; set; }
    public int MinimumStock { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
