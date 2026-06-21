namespace VeterinaryApp.Application.Auth;

public sealed record CurrentUser(int Id, string Username, string DisplayName, string Role);

public sealed record AuthResult(bool Succeeded, CurrentUser? User, string ErrorMessage)
{
    public static AuthResult Success(CurrentUser user) => new(true, user, string.Empty);
    public static AuthResult Failure(string message) => new(false, null, message);
}
