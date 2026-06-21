using System.ComponentModel.DataAnnotations;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Domain.Consultations;

public sealed class Consultation
{
    public int Id { get; set; }

    public int PetId { get; set; }

    public Pet? Pet { get; set; }

    public int VeterinarianUserId { get; set; }

    public AppUser? Veterinarian { get; set; }

    public int? AppointmentId { get; set; }

    public Appointment? Appointment { get; set; }

    public DateTime PerformedAt { get; set; }

    [MaxLength(2000)]
    public required string Symptoms { get; set; }

    [MaxLength(2000)]
    public string? Diagnosis { get; set; }

    [MaxLength(2000)]
    public string? Treatment { get; set; }

    [MaxLength(2000)]
    public string? Observations { get; set; }

    public decimal Fee { get; set; }

    public List<ConsultationProductUsage> ProductUsages { get; set; } = [];

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
