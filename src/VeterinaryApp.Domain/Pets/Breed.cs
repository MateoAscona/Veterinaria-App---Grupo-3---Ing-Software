using System.ComponentModel.DataAnnotations;

namespace VeterinaryApp.Domain.Pets;

public sealed class Breed
{
    public int Id { get; set; }

    [MaxLength(100)]
    public required string Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public int SpeciesId { get; set; }

    public Species? Species { get; set; }

    public ICollection<Pet> Pets { get; set; } = new List<Pet>();
}
