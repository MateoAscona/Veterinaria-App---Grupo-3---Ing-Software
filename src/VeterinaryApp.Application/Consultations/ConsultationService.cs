using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Consultations;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Consultations;

public sealed class ConsultationService(
    IConsultationRepository consultations,
    IAppointmentRepository appointments,
    IPetRepository pets,
    IProductRepository products,
    IUserRepository users,
    ICurrentSession session,
    IPermissionService permissions)
{
    public async Task<IReadOnlyList<ConsultationSummary>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var results = await consultations.SearchAsync(term, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<IReadOnlyList<ConsultationSummary>> ListByPetAsync(int petId, CancellationToken cancellationToken = default)
    {
        if (petId <= 0 || await pets.GetByIdAsync(petId, cancellationToken) is null)
        {
            return [];
        }

        var results = await consultations.ListByPetAsync(petId, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<ConsultationDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var consultation = await consultations.GetByIdAsync(id, cancellationToken);
        return consultation is null ? null : ToDetails(consultation);
    }

    public async Task<IReadOnlyList<ConsultationVeterinarianOption>> GetVeterinarianOptionsAsync(CancellationToken cancellationToken = default)
    {
        var veterinarians = await users.GetActiveVeterinariansAsync(cancellationToken);
        return veterinarians
            .OrderBy(veterinarian => veterinarian.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(veterinarian => new ConsultationVeterinarianOption(veterinarian.Id, veterinarian.DisplayName))
            .ToList();
    }

    public async Task<IReadOnlyList<ConsultationAppointmentCandidate>> GetAppointmentCandidatesAsync(int petId, CancellationToken cancellationToken = default)
    {
        if (petId <= 0 || await pets.GetByIdAsync(petId, cancellationToken) is null)
        {
            return [];
        }

        var candidates = await appointments.GetConsultationCandidatesAsync(petId, cancellationToken);
        return candidates
            .Where(candidate => IsAppointmentAllowedAsOrigin(candidate, petId))
            .OrderByDescending(candidate => candidate.ScheduledAt)
            .ThenByDescending(candidate => candidate.Id)
            .Select(ToAppointmentCandidate)
            .ToList();
    }

    public async Task<SaveResult<int>> SaveAsync(SaveConsultationRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission();
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        var pet = await pets.GetByIdAsync(request.PetId, cancellationToken);
        if (request.PetId <= 0 || pet is null)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar una mascota válida.");
        }

        if (request.PerformedAt == default)
        {
            return SaveResult<int>.Failure("La fecha de la consulta es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(request.Symptoms))
        {
            return SaveResult<int>.Failure("Los síntomas de la consulta son obligatorios.");
        }

        if (request.Fee < 0)
        {
            return SaveResult<int>.Failure("El honorario de la consulta no puede ser negativo.");
        }

        var veterinarianResult = await ValidateVeterinarianAsync(request.VeterinarianUserId, cancellationToken);
        if (!veterinarianResult.Succeeded)
        {
            return SaveResult<int>.Failure(veterinarianResult.ErrorMessage);
        }

        var appointmentId = NormalizeId(request.AppointmentId);
        Appointment? appointment = null;
        if (appointmentId.HasValue)
        {
            var appointmentResult = await ValidateAppointmentAsync(appointmentId.Value, request.PetId, cancellationToken);
            if (!appointmentResult.Succeeded)
            {
                return SaveResult<int>.Failure(appointmentResult.ErrorMessage);
            }

            appointment = appointmentResult.Value;
        }

        var consultation = new Consultation
        {
            PetId = request.PetId,
            Symptoms = request.Symptoms.Trim(),
            VeterinarianUserId = request.VeterinarianUserId
        };

        if (request.Id is > 0)
        {
            consultation = await consultations.GetByIdAsync(request.Id.GetValueOrDefault(), cancellationToken)
                ?? new Consultation
                {
                    PetId = request.PetId,
                    Symptoms = request.Symptoms.Trim(),
                    VeterinarianUserId = request.VeterinarianUserId
                };

            if (consultation.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró la consulta.");
            }
        }

        consultation.PetId = pet.Id;
        consultation.Pet = null;
        consultation.AppointmentId = appointmentId;
        consultation.Appointment = null;
        consultation.VeterinarianUserId = veterinarianResult.Value!.Id;
        consultation.Veterinarian = null;
        consultation.PerformedAt = request.PerformedAt;
        consultation.Symptoms = request.Symptoms.Trim();
        consultation.Diagnosis = Normalize(request.Diagnosis);
        consultation.Treatment = Normalize(request.Treatment);
        consultation.Observations = Normalize(request.Observations);
        consultation.Fee = request.Fee;
        var normalizedResult = NormalizeProductUsages(request.ProductUsages);
        if (!normalizedResult.Succeeded)
        {
            return SaveResult<int>.Failure(normalizedResult.ErrorMessage);
        }

        var normalizedUsages = normalizedResult.Value!;
        var stockResult = await BuildProductUsageChangesAsync(consultation, normalizedUsages, cancellationToken);
        if (!stockResult.Succeeded)
        {
            return SaveResult<int>.Failure(stockResult.ErrorMessage);
        }

        consultation.ProductUsages = stockResult.Value!.FinalUsages.ToList();

        await consultations.SaveWithProductUsageAsync(consultation, stockResult.Value.FinalUsages, stockResult.Value.StockDeltas, cancellationToken);
        return SaveResult<int>.Success(consultation.Id);
    }

    private async Task<SaveResult<ProductUsageChanges>> BuildProductUsageChangesAsync(
        Consultation consultation,
        IReadOnlyList<SaveConsultationProductUsage> requestedUsages,
        CancellationToken cancellationToken)
    {
        var requestedIds = requestedUsages.Select(usage => usage.ProductId).ToHashSet();
        var existingQuantities = consultation.ProductUsages
            .GroupBy(usage => usage.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(usage => usage.Quantity));
        var productIds = requestedIds.Concat(existingQuantities.Keys).Distinct().ToArray();
        var productsById = (await products.GetByIdsAsync(productIds, cancellationToken)).ToDictionary(product => product.Id);

        foreach (var usage in requestedUsages)
        {
            if (!productsById.TryGetValue(usage.ProductId, out var product))
            {
                return SaveResult<ProductUsageChanges>.Failure("El producto indicado no existe.");
            }

            if (!product.IsActive)
            {
                return SaveResult<ProductUsageChanges>.Failure("Solo se pueden registrar productos activos en la consulta.");
            }
        }

        var requestedQuantities = requestedUsages.ToDictionary(usage => usage.ProductId, usage => usage.Quantity);
        var stockDeltas = CalculateStockDeltas(requestedQuantities, existingQuantities);
        var stockError = ValidateStockAvailability(stockDeltas, productsById);
        if (stockError is not null)
        {
            return SaveResult<ProductUsageChanges>.Failure(stockError);
        }

        var finalUsages = requestedUsages
            .Select(usage => new ConsultationProductUsage
            {
                ConsultationId = consultation.Id,
                ProductId = usage.ProductId,
                Product = productsById[usage.ProductId],
                Quantity = usage.Quantity
            })
            .ToList();

        return SaveResult<ProductUsageChanges>.Success(new ProductUsageChanges(finalUsages, stockDeltas));
    }

    private static SaveResult<IReadOnlyList<SaveConsultationProductUsage>> NormalizeProductUsages(IReadOnlyList<SaveConsultationProductUsage> usages)
    {
        if (usages.Any(usage => usage.ProductId <= 0 || usage.Quantity <= 0))
        {
            return SaveResult<IReadOnlyList<SaveConsultationProductUsage>>.Failure("La cantidad de producto usada debe ser mayor a cero.");
        }

        var normalized = usages
            .GroupBy(usage => usage.ProductId)
            .Select(group => new SaveConsultationProductUsage(group.Key, group.Sum(usage => usage.Quantity)))
            .OrderBy(usage => usage.ProductId)
            .ToList();

        return SaveResult<IReadOnlyList<SaveConsultationProductUsage>>.Success(normalized);
    }

    private static IReadOnlyDictionary<int, int> CalculateStockDeltas(
        IReadOnlyDictionary<int, int> requestedQuantities,
        IReadOnlyDictionary<int, int> existingQuantities) =>
        requestedQuantities.Keys
            .Concat(existingQuantities.Keys)
            .Distinct()
            .Select(productId =>
            {
                requestedQuantities.TryGetValue(productId, out var requestedQuantity);
                existingQuantities.TryGetValue(productId, out var existingQuantity);
                return new KeyValuePair<int, int>(productId, existingQuantity - requestedQuantity);
            })
            .Where(delta => delta.Value != 0)
            .ToDictionary(delta => delta.Key, delta => delta.Value);

    private static string? ValidateStockAvailability(IReadOnlyDictionary<int, int> stockDeltas, IReadOnlyDictionary<int, Product> productsById)
    {
        foreach (var (productId, delta) in stockDeltas)
        {
            if (delta >= 0)
            {
                continue;
            }

            if (!productsById.TryGetValue(productId, out var product) || product.CurrentStock + delta < 0)
            {
                return "No hay stock suficiente para registrar los productos usados.";
            }
        }

        return null;
    }

    private string? ValidateMutationPermission()
    {
        var role = session.User?.Role;
        return role is null || !permissions.CanMutateConsultations(role)
            ? "El usuario actual no puede guardar consultas."
            : null;
    }

    private async Task<SaveResult<AppUser>> ValidateVeterinarianAsync(int veterinarianUserId, CancellationToken cancellationToken)
    {
        if (veterinarianUserId <= 0)
        {
            return SaveResult<AppUser>.Failure("Es obligatorio seleccionar un veterinario activo.");
        }

        var veterinarian = await users.GetByIdAsync(veterinarianUserId, cancellationToken);
        return veterinarian is null || !veterinarian.IsActive || veterinarian.Role?.Name != RoleName.Veterinarian
            ? SaveResult<AppUser>.Failure("El profesional asignado debe ser un veterinario activo.")
            : SaveResult<AppUser>.Success(veterinarian);
    }

    private async Task<SaveResult<Appointment>> ValidateAppointmentAsync(int appointmentId, int petId, CancellationToken cancellationToken)
    {
        var appointment = await appointments.GetByIdAsync(appointmentId, cancellationToken);
        if (appointment is null)
        {
            return SaveResult<Appointment>.Failure("El turno seleccionado no existe.");
        }

        if (!appointment.AttendingPets.Any(attendingPet => attendingPet.PetId == petId))
        {
            return SaveResult<Appointment>.Failure("El turno seleccionado debe incluir a la mascota elegida.");
        }

        if (appointment.Status is AppointmentStatus.Canceled or AppointmentStatus.NoShow)
        {
            return SaveResult<Appointment>.Failure("No se puede vincular un turno cancelado o ausente.");
        }

        return SaveResult<Appointment>.Success(appointment);
    }

    private static bool IsAppointmentAllowedAsOrigin(Appointment appointment, int petId) =>
        appointment.Status is not (AppointmentStatus.Canceled or AppointmentStatus.NoShow)
        && appointment.AttendingPets.Any(attendingPet => attendingPet.PetId == petId);

    private static int? NormalizeId(int? value) => value is > 0 ? value.Value : null;

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ConsultationSummary ToSummary(Consultation consultation) =>
        new(
            consultation.Id,
            consultation.PerformedAt,
            consultation.Pet?.Name ?? string.Empty,
            consultation.Pet?.Client?.FullName ?? string.Empty,
            consultation.Veterinarian?.DisplayName ?? string.Empty,
            consultation.Fee,
            consultation.AppointmentId);

    private static ConsultationAppointmentCandidate ToAppointmentCandidate(Appointment appointment) =>
        new(
            appointment.Id,
            appointment.ScheduledAt,
            appointment.Client?.FullName ?? string.Empty,
            appointment.Motive,
            appointment.Status,
            appointment.AssignedDoctor?.DisplayName);

    private static ConsultationDetails ToDetails(Consultation consultation) =>
        new(
            consultation.Id,
            consultation.PetId,
            consultation.Pet?.Name ?? string.Empty,
            consultation.Pet?.Client?.FullName ?? string.Empty,
            consultation.AppointmentId,
            consultation.Appointment?.ScheduledAt,
            consultation.Appointment?.Motive,
            consultation.VeterinarianUserId,
            consultation.Veterinarian?.DisplayName ?? string.Empty,
            consultation.PerformedAt,
            consultation.Symptoms,
            consultation.Diagnosis,
            consultation.Treatment,
            consultation.Observations,
            consultation.Fee,
            consultation.ProductUsages
                .OrderBy(usage => usage.Product?.Description ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(usage => new ConsultationProductUsageItem(
                    usage.ProductId,
                    usage.Product?.Description ?? string.Empty,
                    usage.Quantity,
                    usage.Product?.IsActive ?? false))
                .ToList());

    private sealed record ProductUsageChanges(IReadOnlyList<ConsultationProductUsage> FinalUsages, IReadOnlyDictionary<int, int> StockDeltas);
}
