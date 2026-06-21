using System.ComponentModel.DataAnnotations;
using VeterinaryApp.Domain.Clients;

namespace VeterinaryApp.Domain.Sales;

public sealed class Sale
{
    private decimal _totalAmount;

    public int Id { get; set; }

    public int ClientId { get; set; }

    public Client? Client { get; set; }

    public DateTime SoldAt { get; set; }

    public decimal TotalAmount
    {
        get => _totalAmount;
        set => _totalAmount = SnapAmount(value);
    }

    public bool IsActive { get; set; } = true;

    public ICollection<SaleLine> Lines { get; set; } = new List<SaleLine>();

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public void ReplaceLines(IEnumerable<SaleLine> lines)
    {
        Lines = lines.ToList();
        RecalculateTotal();
    }

    public void RecalculateTotal()
    {
        foreach (var line in Lines)
        {
            line.RefreshTotal();
        }

        TotalAmount = Lines.Sum(line => line.LineTotal);
    }

    private static decimal SnapAmount(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
