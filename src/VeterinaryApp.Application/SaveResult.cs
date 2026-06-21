namespace VeterinaryApp.Application;

public sealed record SaveResult<T>(bool Succeeded, T? Value, string ErrorMessage)
{
    public static SaveResult<T> Success(T value) => new(true, value, string.Empty);
    public static SaveResult<T> Failure(string message) => new(false, default, message);
}
