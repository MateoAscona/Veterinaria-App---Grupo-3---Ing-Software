using VeterinaryApp.Domain.Pets;

namespace VeterinaryApp.Application.Pets;

public sealed record PetLookupOption(int Id, string Description, bool IsActive);

public sealed record SaveSpeciesRequest(int? Id, string Description, bool IsActive);

public sealed record SaveBreedRequest(int? Id, int SpeciesId, string Description, bool IsActive);

public sealed record PetSummary(int Id, string Name, int SpeciesId, string Species, int? BreedId, string? Breed, string SexDisplay, string ClientName, bool IsActive);

public sealed record PetDetails(int Id, string Name, int SpeciesId, string Species, int? BreedId, string? Breed, DateOnly? BirthDate, PetSex Sex, string? Color, string? Observations, bool IsActive, int ClientId, string ClientName);

public sealed record SavePetRequest(int? Id, string Name, int SpeciesId, int? BreedId, DateOnly? BirthDate, PetSex Sex, string? Color, string? Observations, bool IsActive, int ClientId)
{
    public string? SpeciesDescription { get; init; }
    public string? BreedDescription { get; init; }

    public SavePetRequest(int? id, string name, string species, string? breed, DateOnly? birthDate, PetSex sex, string? color, string? observations, bool isActive, int clientId)
        : this(id, name, ResolveSpeciesId(species), null, birthDate, sex, color, observations, isActive, clientId)
    {
        SpeciesDescription = Normalize(species);
        BreedDescription = Normalize(breed);
    }

    private static int ResolveSpeciesId(string species) =>
        Species.TryResolveCanonicalId(species, out var speciesId) ? speciesId : 0;

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
