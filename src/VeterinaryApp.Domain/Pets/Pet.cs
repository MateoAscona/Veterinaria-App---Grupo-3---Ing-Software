using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using VeterinaryApp.Domain.Clients;

namespace VeterinaryApp.Domain.Pets;

public sealed class Pet
{
    public int Id { get; set; }

    [MaxLength(120)]
    public required string Name { get; set; }

    public int SpeciesId { get; set; }

    public int? BreedId { get; set; }

    [MaxLength(80)]
    public string? LegacySpecies { get; set; }

    [MaxLength(100)]
    public string? LegacyBreed { get; set; }

    [NotMapped]
    public string Species
    {
        get => SpeciesLookup?.Description ?? LegacySpecies ?? string.Empty;
        set
        {
            LegacySpecies = global::VeterinaryApp.Domain.Pets.Species.CanonicalizeDescription(value) ?? string.Empty;
            if (global::VeterinaryApp.Domain.Pets.Species.TryResolveCanonicalId(LegacySpecies, out var speciesId))
            {
                SpeciesId = speciesId;
            }
        }
    }

    [NotMapped]
    public string? Breed
    {
        get => BreedLookup?.Description ?? LegacyBreed;
        set => LegacyBreed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public DateOnly? BirthDate { get; set; }

    public PetSex Sex { get; set; } = PetSex.Unknown;

    [MaxLength(80)]
    public string? Color { get; set; }

    [MaxLength(1000)]
    public string? Observations { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public int ClientId { get; set; }

    public global::VeterinaryApp.Domain.Pets.Species? SpeciesLookup { get; set; }

    public Breed? BreedLookup { get; set; }

    public Client? Client { get; set; }
}
