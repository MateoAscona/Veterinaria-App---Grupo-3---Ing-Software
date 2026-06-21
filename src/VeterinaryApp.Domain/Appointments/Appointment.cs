using System.ComponentModel.DataAnnotations;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Domain.Appointments;

public sealed class Appointment
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    public Client? Client { get; set; }

    public DateTime ScheduledAt { get; set; }

    [MaxLength(250)]
    public required string Motive { get; set; }

    public int? AssignedDoctorUserId { get; set; }

    public AppUser? AssignedDoctor { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<AppointmentPet> AttendingPets { get; set; } = new List<AppointmentPet>();
}

public sealed class AppointmentPet
{
    public int AppointmentId { get; set; }

    public Appointment? Appointment { get; set; }

    public int PetId { get; set; }

    public Pet? Pet { get; set; }
}
