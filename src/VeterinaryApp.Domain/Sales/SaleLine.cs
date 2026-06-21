using VeterinaryApp.Domain.Products;

namespace VeterinaryApp.Domain.Sales;

public sealed class SaleLine
{
    private decimal _lineTotal;
    private int _quantity;
    private decimal _unitPrice;

    public int Id { get; set; }

    public int SaleId { get; set; }

    public Sale? Sale { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public int Quantity
    {
        get => _quantity;
        set
        {
            _quantity = value;
            RefreshTotal();
        }
    }

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            _unitPrice = SnapAmount(value);
            RefreshTotal();
        }
    }

    public decimal LineTotal
    {
        get => _lineTotal;
        set => _lineTotal = SnapAmount(value);
    }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public void RefreshTotal() => LineTotal = UnitPrice * Quantity;

    private static decimal SnapAmount(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
