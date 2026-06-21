using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Domain.Users;

namespace VeterinaryApp.Application.Appointments;

public sealed class AppointmentService(
    IAppointmentRepository appointments,
    IClientRepository clients,
    IPetRepository pets,
    IUserRepository users,
    ICurrentSession session,
    IPermissionService permissions)
{
    private static readonly TimeOnly ClinicOpeningTime = new(8, 0);
    private static readonly TimeOnly ClinicClosingTime = new(18, 0);
    private static readonly TimeOnly[] AllowedStartTimes = Enumerable.Range(8, 10)
        .Select(hour => new TimeOnly(hour, 0))
        .ToArray();

    public async Task<IReadOnlyList<AppointmentSummary>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var results = await appointments.SearchAsync(term, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<AppointmentDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var appointment = await appointments.GetByIdAsync(id, cancellationToken);
        return appointment is null ? null : ToDetails(appointment);
    }

    public async Task<IReadOnlyList<AppointmentDoctorOption>> GetAssignableDoctorsAsync(CancellationToken cancellationToken = default)
    {
        var doctors = await users.GetActiveVeterinariansAsync(cancellationToken);
        return doctors
            .OrderBy(doctor => doctor.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(doctor => new AppointmentDoctorOption(doctor.Id, doctor.DisplayName))
            .ToList();
    }

    public async Task<IReadOnlyList<DateTime>> GetAvailableSlotsAsync(DateOnly day, int veterinarianUserId, int? excludingAppointmentId = null, CancellationToken cancellationToken = default)
    {
        var doctorValidation = await ValidateDoctorAsync(veterinarianUserId, cancellationToken);
        if (doctorValidation is not null)
        {
            return [];
        }

        var bookedSlots = await appointments.GetBookedSlotsAsync(veterinarianUserId, day, excludingAppointmentId, cancellationToken);
        var bookedSet = bookedSlots.ToHashSet();

        return AllowedStartTimes
            .Select(startTime => day.ToDateTime(startTime))
            .Where(slot => !bookedSet.Contains(slot))
            .ToList();
    }

    public async Task<SaveResult<int>> SaveAsync(SaveAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission();
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        if (request.ClientId <= 0 || await clients.GetByIdAsync(request.ClientId, cancellationToken) is null)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar un cliente válido.");
        }

        if (request.ScheduledAt == default)
        {
            return SaveResult<int>.Failure("La fecha y hora del turno son obligatorias.");
        }

        if (string.IsNullOrWhiteSpace(request.Motive))
        {
            return SaveResult<int>.Failure("El motivo del turno es obligatorio.");
        }

        if (!IsAllowedScheduledAt(request.ScheduledAt))
        {
            return SaveResult<int>.Failure("El horario del turno debe comenzar en una hora exacta entre las 08:00 y las 17:00.");
        }

        var doctorValidation = await ValidateDoctorAsync(request.AssignedDoctorUserId, cancellationToken);
        if (doctorValidation is not null)
        {
            return SaveResult<int>.Failure(doctorValidation);
        }

        var appointment = new Appointment { ClientId = request.ClientId, Motive = request.Motive.Trim() };
        if (request.Id is > 0)
        {
            appointment = await appointments.GetByIdAsync(request.Id.GetValueOrDefault(), cancellationToken)
                ?? new Appointment { ClientId = request.ClientId, Motive = request.Motive.Trim() };

            if (appointment.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró el turno.");
            }

            var transitionError = ValidateStatusTransition(appointment.Status, request.Status);
            if (transitionError is not null)
            {
                return SaveResult<int>.Failure(transitionError);
            }
        }

        var attendingPetsResult = await BuildAttendingPetsAsync(request.ClientId, request.AttendingPetIds, cancellationToken);
        if (!attendingPetsResult.Succeeded)
        {
            return SaveResult<int>.Failure(attendingPetsResult.ErrorMessage);
        }

        appointment.ClientId = request.ClientId;
        appointment.ScheduledAt = request.ScheduledAt;
        appointment.Motive = request.Motive.Trim();
        appointment.AssignedDoctorUserId = request.AssignedDoctorUserId;
        appointment.Status = request.Status;
        appointment.AttendingPets = attendingPetsResult.Value!;

        if (await appointments.ExistsConflictAsync(request.AssignedDoctorUserId!.Value, request.ScheduledAt, appointment.Id == 0 ? null : appointment.Id, cancellationToken))
        {
            return SaveResult<int>.Failure("El veterinario seleccionado ya tiene un turno asignado para esa fecha y hora.");
        }

        try
        {
            await appointments.SaveAsync(appointment, cancellationToken);
        }
        catch (AppointmentConflictException)
        {
            return SaveResult<int>.Failure("El veterinario seleccionado ya tiene un turno asignado para esa fecha y hora.");
        }

        return SaveResult<int>.Success(appointment.Id);
    }

    public async Task<SaveResult<int>> ChangeStatusAsync(int appointmentId, AppointmentStatus status, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission();
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        var appointment = await appointments.GetByIdAsync(appointmentId, cancellationToken);
        if (appointment is null)
        {
            return SaveResult<int>.Failure("No se encontró el turno.");
        }

        var transitionError = ValidateStatusTransition(appointment.Status, status);
        if (transitionError is not null)
        {
            return SaveResult<int>.Failure(transitionError);
        }

        appointment.Status = status;
        await appointments.SaveAsync(appointment, cancellationToken);
        return SaveResult<int>.Success(appointment.Id);
    }

    private string? ValidateMutationPermission()
    {
        var role = session.User?.Role;
        return role is null || !permissions.CanMutateAppointments(role)
            ? "El usuario actual no puede guardar turnos."
            : null;
    }

    private async Task<string?> ValidateDoctorAsync(int? assignedDoctorUserId, CancellationToken cancellationToken)
    {
        if (assignedDoctorUserId is null)
        {
            return "Es obligatorio seleccionar un veterinario activo.";
        }

        var doctor = await users.GetByIdAsync(assignedDoctorUserId.Value, cancellationToken);
        return doctor is null || !doctor.IsActive || doctor.Role?.Name != RoleName.Veterinarian
            ? "El profesional asignado debe ser un veterinario activo."
            : null;
    }

    private static bool IsAllowedScheduledAt(DateTime scheduledAt)
    {
        var time = TimeOnly.FromDateTime(scheduledAt);
        return scheduledAt != default
            && scheduledAt.Minute == 0
            && scheduledAt.Second == 0
            && scheduledAt.Millisecond == 0
            && time >= ClinicOpeningTime
            && time < ClinicClosingTime
            && AllowedStartTimes.Contains(time);
    }

    private async Task<SaveResult<List<AppointmentPet>>> BuildAttendingPetsAsync(int clientId, IReadOnlyCollection<int> petIds, CancellationToken cancellationToken)
    {
        var uniquePetIds = petIds.Where(id => id > 0).Distinct().ToArray();
        var attendingPets = new List<AppointmentPet>(uniquePetIds.Length);

        foreach (var petId in uniquePetIds)
        {
            var pet = await pets.GetByIdAsync(petId, cancellationToken);
            if (pet is null || pet.ClientId != clientId)
            {
                return SaveResult<List<AppointmentPet>>.Failure("Todas las mascotas seleccionadas deben pertenecer al cliente del turno.");
            }

            attendingPets.Add(new AppointmentPet { PetId = pet.Id, Pet = pet });
        }

        return SaveResult<List<AppointmentPet>>.Success(attendingPets);
    }

    private static string? ValidateStatusTransition(AppointmentStatus currentStatus, AppointmentStatus nextStatus)
    {
        if (currentStatus == nextStatus)
        {
            return null;
        }

        return currentStatus switch
        {
            AppointmentStatus.Scheduled => null,
            AppointmentStatus.Completed when nextStatus == AppointmentStatus.Canceled => "No se puede cancelar un turno completado.",
            AppointmentStatus.Completed => "Un turno completado no puede cambiar de estado.",
            AppointmentStatus.Canceled => "Un turno cancelado no puede cambiar de estado.",
            AppointmentStatus.NoShow => "Un turno ausente no puede cambiar de estado.",
            _ => null
        };
    }

    private static AppointmentSummary ToSummary(Appointment appointment) =>
        new(
            appointment.Id,
            appointment.ScheduledAt,
            appointment.Client?.FullName ?? string.Empty,
            appointment.Motive,
            appointment.Status,
            appointment.AssignedDoctor?.DisplayName,
            appointment.AttendingPets.Count);

    private static AppointmentDetails ToDetails(Appointment appointment) =>
        new(
            appointment.Id,
            appointment.ClientId,
            appointment.Client?.FullName ?? string.Empty,
            appointment.ScheduledAt,
            appointment.Motive,
            appointment.AssignedDoctorUserId,
            appointment.AssignedDoctor?.DisplayName,
            appointment.Status,
            appointment.AttendingPets.Select(attendingPet => new AppointmentAttendingPet(attendingPet.PetId, attendingPet.Pet?.Name ?? string.Empty)).ToList());
}
