namespace VeterinaryApp.Application.Appointments;

public sealed class AppointmentConflictException(string message) : Exception(message);
