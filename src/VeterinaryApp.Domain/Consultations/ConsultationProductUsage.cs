using VeterinaryApp.Domain.Products;

namespace VeterinaryApp.Domain.Consultations;

public sealed class ConsultationProductUsage
{
    public int Id { get; set; }

    public int ConsultationId { get; set; }

    public Consultation? Consultation { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public int Quantity { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
