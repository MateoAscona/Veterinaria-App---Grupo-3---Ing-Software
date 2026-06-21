using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Appointments;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Appointments;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Appointments;

public sealed class AppointmentRepository(VeterinaryDbContext dbContext) : IAppointmentRepository
{
    public async Task<IReadOnlyList<Appointment>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var query = BuildAggregateQuery(dbContext.Appointments.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(appointment =>
                appointment.Motive.Contains(normalized) ||
                (appointment.Client != null && appointment.Client.FullName.Contains(normalized)) ||
                (appointment.AssignedDoctor != null && appointment.AssignedDoctor.DisplayName.Contains(normalized)));
        }

        return await query
            .OrderBy(appointment => appointment.ScheduledAt)
            .ThenBy(appointment => appointment.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public Task<Appointment?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Appointments.AsNoTracking())
            .SingleOrDefaultAsync(appointment => appointment.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Appointment>> GetConsultationCandidatesAsync(int petId, CancellationToken cancellationToken = default)
    {
        return await BuildAggregateQuery(dbContext.Appointments.AsNoTracking())
            .Where(appointment =>
                appointment.Status != AppointmentStatus.Canceled
                && appointment.Status != AppointmentStatus.NoShow
                && appointment.AttendingPets.Any(attendingPet => attendingPet.PetId == petId))
            .OrderByDescending(appointment => appointment.ScheduledAt)
            .ThenByDescending(appointment => appointment.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DateTime>> GetBookedSlotsAsync(int veterinarianUserId, DateOnly day, int? excludingAppointmentId, CancellationToken cancellationToken = default)
    {
        var (dayStart, nextDayStart) = GetDayRange(day);

        return await BuildConflictQuery(veterinarianUserId, dayStart, nextDayStart, excludingAppointmentId)
            .OrderBy(appointment => appointment.ScheduledAt)
            .Select(appointment => appointment.ScheduledAt)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsConflictAsync(int veterinarianUserId, DateTime scheduledAt, int? excludingAppointmentId, CancellationToken cancellationToken = default) =>
        BuildConflictQuery(veterinarianUserId, scheduledAt, scheduledAt.AddTicks(1), excludingAppointmentId)
            .AnyAsync(appointment => appointment.ScheduledAt == scheduledAt, cancellationToken);

    public async Task SaveAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        NormalizeAttendingPets(appointment.AttendingPets);

        try
        {
            if (appointment.Id == 0)
            {
                dbContext.Appointments.Add(appointment);
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            var persisted = await dbContext.Appointments
                .Include(current => current.AttendingPets)
                .SingleOrDefaultAsync(current => current.Id == appointment.Id, cancellationToken)
                ?? throw new InvalidOperationException($"Appointment {appointment.Id} was not found.");

            persisted.ClientId = appointment.ClientId;
            persisted.ScheduledAt = appointment.ScheduledAt;
            persisted.Motive = appointment.Motive;
            persisted.AssignedDoctorUserId = appointment.AssignedDoctorUserId;
            persisted.Status = appointment.Status;

            SyncAttendingPets(persisted, appointment.AttendingPets);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsVeterinarianScheduleConflict(exception))
        {
            throw new AppointmentConflictException("The selected veterinarian already has an appointment for the requested date and time.");
        }
    }

    private static IQueryable<Appointment> BuildAggregateQuery(IQueryable<Appointment> query) =>
        query
            .Include(appointment => appointment.Client)
            .Include(appointment => appointment.AssignedDoctor)
            .Include(appointment => appointment.AttendingPets)
                .ThenInclude(attendingPet => attendingPet.Pet);

    private IQueryable<Appointment> BuildConflictQuery(int veterinarianUserId, DateTime rangeStart, DateTime rangeEnd, int? excludingAppointmentId) =>
        dbContext.Appointments
            .AsNoTracking()
            .Where(appointment =>
                appointment.AssignedDoctorUserId == veterinarianUserId
                && appointment.Status != AppointmentStatus.Canceled
                && appointment.ScheduledAt >= rangeStart
                && appointment.ScheduledAt < rangeEnd
                && (!excludingAppointmentId.HasValue || appointment.Id != excludingAppointmentId.Value));

    private static (DateTime DayStart, DateTime NextDayStart) GetDayRange(DateOnly day)
    {
        var dayStart = day.ToDateTime(TimeOnly.MinValue);
        return (dayStart, dayStart.AddDays(1));
    }

    private static void SyncAttendingPets(Appointment persisted, IEnumerable<AppointmentPet> desiredAttendees)
    {
        var desiredPetIds = desiredAttendees
            .Select(attendingPet => attendingPet.PetId)
            .Where(id => id > 0)
            .Distinct()
            .ToHashSet();

        foreach (var existing in persisted.AttendingPets.Where(attendingPet => !desiredPetIds.Contains(attendingPet.PetId)).ToList())
        {
            persisted.AttendingPets.Remove(existing);
        }

        foreach (var petId in desiredPetIds.Where(petId => persisted.AttendingPets.All(attendingPet => attendingPet.PetId != petId)))
        {
            persisted.AttendingPets.Add(new AppointmentPet { AppointmentId = persisted.Id, PetId = petId });
        }
    }

    private static void NormalizeAttendingPets(IEnumerable<AppointmentPet> attendingPets)
    {
        foreach (var attendingPet in attendingPets)
        {
            attendingPet.Appointment = null;
        }
    }

    private static bool IsVeterinarianScheduleConflict(DbUpdateException exception)
    {
        if (exception.InnerException is SqliteException sqliteException)
        {
            return sqliteException.SqliteErrorCode == 19
                && (sqliteException.Message.Contains("Appointments.AssignedDoctorUserId, Appointments.ScheduledAt", StringComparison.OrdinalIgnoreCase)
                    || sqliteException.Message.Contains("IX_Appointments_AssignedDoctorUserId_ScheduledAt", StringComparison.OrdinalIgnoreCase));
        }

        return exception.Message.Contains("Appointments.AssignedDoctorUserId, Appointments.ScheduledAt", StringComparison.OrdinalIgnoreCase)
            || exception.Message.Contains("IX_Appointments_AssignedDoctorUserId_ScheduledAt", StringComparison.OrdinalIgnoreCase);
    }
}
