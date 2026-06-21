using System.ComponentModel.DataAnnotations;

namespace VeterinaryApp.Domain.Pets;

public sealed class Species
{
    public const int DogId = 1;
    public const int CatId = 2;
    public const string DogDescription = "Perro";
    public const string CatDescription = "Gato";

    public int Id { get; set; }

    [MaxLength(80)]
    public required string Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Breed> Breeds { get; set; } = new List<Breed>();

    public ICollection<Pet> Pets { get; set; } = new List<Pet>();

    public static string? CanonicalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var trimmed = description.Trim();
        if (trimmed.Equals("Dog", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals(DogDescription, StringComparison.OrdinalIgnoreCase))
        {
            return DogDescription;
        }

        if (trimmed.Equals("Cat", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals(CatDescription, StringComparison.OrdinalIgnoreCase))
        {
            return CatDescription;
        }

        return trimmed;
    }

    public static bool TryResolveCanonicalId(string? description, out int id)
    {
        var canonicalDescription = CanonicalizeDescription(description);
        if (string.Equals(canonicalDescription, DogDescription, StringComparison.OrdinalIgnoreCase))
        {
            id = DogId;
            return true;
        }

        if (string.Equals(canonicalDescription, CatDescription, StringComparison.OrdinalIgnoreCase))
        {
            id = CatId;
            return true;
        }

        id = default;
        return false;
    }
}
