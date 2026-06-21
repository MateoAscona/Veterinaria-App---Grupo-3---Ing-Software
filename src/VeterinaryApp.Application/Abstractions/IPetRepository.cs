using VeterinaryApp.Domain.Pets;

namespace VeterinaryApp.Application.Abstractions;

public interface IPetRepository
{
    Task<IReadOnlyList<Pet>> SearchAsync(string? term, CancellationToken cancellationToken = default);
    Task<Pet?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Species>> ListSpeciesAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Breed>> ListBreedsAsync(int speciesId, bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<Species?> GetSpeciesByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Breed?> GetBreedByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Species?> GetSpeciesByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default);
    Task<Breed?> GetBreedByDescriptionAsync(int speciesId, string description, int? excludingId = null, CancellationToken cancellationToken = default);
    Task SaveSpeciesAsync(Species species, CancellationToken cancellationToken = default);
    Task SaveBreedAsync(Breed breed, CancellationToken cancellationToken = default);
    Task SaveAsync(Pet pet, CancellationToken cancellationToken = default);
}
