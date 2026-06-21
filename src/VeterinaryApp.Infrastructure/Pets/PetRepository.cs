using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Pets;

public sealed class PetRepository(VeterinaryDbContext dbContext) : IPetRepository
{
    public async Task<IReadOnlyList<Pet>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var query = BuildAggregateQuery(dbContext.Pets.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(pet =>
                pet.Name.Contains(normalized) ||
                (pet.Client != null && pet.Client.FullName.Contains(normalized)) ||
                (pet.SpeciesLookup != null && pet.SpeciesLookup.Description.Contains(normalized)) ||
                (pet.BreedLookup != null && pet.BreedLookup.Description.Contains(normalized)) ||
                (pet.LegacySpecies != null && pet.LegacySpecies.Contains(normalized)) ||
                (pet.LegacyBreed != null && pet.LegacyBreed.Contains(normalized)));
        }

        return await query.OrderBy(pet => pet.Name).Take(100).ToListAsync(cancellationToken);
    }

    public Task<Pet?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Pets)
            .SingleOrDefaultAsync(pet => pet.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Species>> ListSpeciesAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Species.AsQueryable();
        if (activeOnly)
        {
            query = query.Where(species => species.IsActive);
        }

        return await query
            .OrderBy(species => species.Description)
            .ThenBy(species => species.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Breed>> ListBreedsAsync(int speciesId, bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Breeds.Where(breed => breed.SpeciesId == speciesId);
        if (activeOnly)
        {
            query = query.Where(breed => breed.IsActive);
        }

        return await query
            .OrderBy(breed => breed.Description)
            .ThenBy(breed => breed.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Species?> GetSpeciesByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Species.SingleOrDefaultAsync(species => species.Id == id, cancellationToken);

    public Task<Breed?> GetBreedByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Breeds
            .Include(breed => breed.Species)
            .SingleOrDefaultAsync(breed => breed.Id == id, cancellationToken);

    public Task<Species?> GetSpeciesByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default)
    {
        var normalized = description.Trim();
        return dbContext.Species.AsNoTracking()
            .SingleOrDefaultAsync(species => species.Description == normalized
                && (!excludingId.HasValue || species.Id != excludingId.Value), cancellationToken);
    }

    public Task<Breed?> GetBreedByDescriptionAsync(int speciesId, string description, int? excludingId = null, CancellationToken cancellationToken = default)
    {
        var normalized = description.Trim();
        return dbContext.Breeds.AsNoTracking()
            .SingleOrDefaultAsync(breed => breed.SpeciesId == speciesId
                && breed.Description == normalized
                && (!excludingId.HasValue || breed.Id != excludingId.Value), cancellationToken);
    }

    public async Task SaveSpeciesAsync(Species species, CancellationToken cancellationToken = default)
    {
        if (species.Id == 0)
        {
            dbContext.Species.Add(species);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var persisted = await dbContext.Species.SingleOrDefaultAsync(current => current.Id == species.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Species {species.Id} was not found.");

        persisted.Description = species.Description;
        persisted.IsActive = species.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveBreedAsync(Breed breed, CancellationToken cancellationToken = default)
    {
        if (breed.Id == 0)
        {
            dbContext.Breeds.Add(breed);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var persisted = await dbContext.Breeds.SingleOrDefaultAsync(current => current.Id == breed.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Breed {breed.Id} was not found.");

        persisted.SpeciesId = breed.SpeciesId;
        persisted.Description = breed.Description;
        persisted.IsActive = breed.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(Pet pet, CancellationToken cancellationToken = default)
    {
        if (pet.Id == 0)
        {
            dbContext.Pets.Add(pet);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IQueryable<Pet> BuildAggregateQuery(IQueryable<Pet> query) =>
        query
            .Include(pet => pet.Client)
            .Include(pet => pet.SpeciesLookup)
            .Include(pet => pet.BreedLookup);
}

