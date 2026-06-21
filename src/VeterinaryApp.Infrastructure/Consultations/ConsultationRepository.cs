using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Consultations;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Consultations;

public sealed class ConsultationRepository(VeterinaryDbContext dbContext) : IConsultationRepository
{
    public async Task<IReadOnlyList<Consultation>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var query = BuildAggregateQuery(dbContext.Consultations.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(consultation =>
                consultation.Symptoms.Contains(normalized)
                || (consultation.Diagnosis != null && consultation.Diagnosis.Contains(normalized))
                || (consultation.Treatment != null && consultation.Treatment.Contains(normalized))
                || (consultation.Observations != null && consultation.Observations.Contains(normalized))
                || (consultation.Pet != null && consultation.Pet.Name.Contains(normalized))
                || (consultation.Pet != null && consultation.Pet.Client != null && consultation.Pet.Client.FullName.Contains(normalized))
                || (consultation.Veterinarian != null && consultation.Veterinarian.DisplayName.Contains(normalized))
                || (consultation.Appointment != null && consultation.Appointment.Motive.Contains(normalized)));
        }

        return await query
            .OrderByDescending(consultation => consultation.PerformedAt)
            .ThenByDescending(consultation => consultation.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Consultation>> ListByPetAsync(int petId, CancellationToken cancellationToken = default) =>
        await BuildAggregateQuery(dbContext.Consultations.AsNoTracking())
            .Where(consultation => consultation.PetId == petId)
            .OrderByDescending(consultation => consultation.PerformedAt)
            .ThenByDescending(consultation => consultation.Id)
            .ToListAsync(cancellationToken);

    public Task<Consultation?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Consultations.AsNoTracking())
            .SingleOrDefaultAsync(consultation => consultation.Id == id, cancellationToken);

    public async Task SaveAsync(Consultation consultation, CancellationToken cancellationToken = default)
    {
        await SaveWithProductUsageAsync(consultation, consultation.ProductUsages, new Dictionary<int, int>(), cancellationToken);
    }

    public async Task SaveWithProductUsageAsync(
        Consultation consultation,
        IReadOnlyList<ConsultationProductUsage> productUsages,
        IReadOnlyDictionary<int, int> stockDeltas,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (consultation.Id == 0)
        {
            dbContext.Consultations.Add(consultation);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var persisted = await dbContext.Consultations
                .SingleOrDefaultAsync(current => current.Id == consultation.Id, cancellationToken)
                ?? throw new InvalidOperationException($"Consultation {consultation.Id} was not found.");

            persisted.PetId = consultation.PetId;
            persisted.AppointmentId = consultation.AppointmentId;
            persisted.VeterinarianUserId = consultation.VeterinarianUserId;
            persisted.PerformedAt = consultation.PerformedAt;
            persisted.Symptoms = consultation.Symptoms;
            persisted.Diagnosis = consultation.Diagnosis;
            persisted.Treatment = consultation.Treatment;
            persisted.Observations = consultation.Observations;
            persisted.Fee = consultation.Fee;
        }

        var existingUsages = await dbContext.ConsultationProductUsages
            .Where(usage => usage.ConsultationId == consultation.Id)
            .ToListAsync(cancellationToken);
        dbContext.ConsultationProductUsages.RemoveRange(existingUsages);

        foreach (var usage in productUsages)
        {
            dbContext.ConsultationProductUsages.Add(new ConsultationProductUsage
            {
                ConsultationId = consultation.Id,
                ProductId = usage.ProductId,
                Quantity = usage.Quantity,
                CreatedAtUtc = usage.CreatedAtUtc
            });
        }

        foreach (var (productId, delta) in stockDeltas)
        {
            var product = await dbContext.Products.SingleOrDefaultAsync(current => current.Id == productId, cancellationToken)
                ?? throw new InvalidOperationException($"Product {productId} was not found.");
            product.CurrentStock += delta;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static IQueryable<Consultation> BuildAggregateQuery(IQueryable<Consultation> query) =>
        query
            .Include(consultation => consultation.Pet)
                .ThenInclude(pet => pet!.Client)
            .Include(consultation => consultation.Veterinarian)
            .Include(consultation => consultation.Appointment)
                .ThenInclude(appointment => appointment!.Client)
            .Include(consultation => consultation.Appointment)
                .ThenInclude(appointment => appointment!.AssignedDoctor)
            .Include(consultation => consultation.Appointment)
                .ThenInclude(appointment => appointment!.AttendingPets)
                    .ThenInclude(attendingPet => attendingPet.Pet)
            .Include(consultation => consultation.ProductUsages)
                .ThenInclude(usage => usage.Product);
}
