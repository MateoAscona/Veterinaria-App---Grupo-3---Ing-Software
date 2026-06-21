using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;

namespace VeterinaryApp.Infrastructure.Auth;

public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ICurrentSession currentSession) : IAuthService
{
    public async Task<AuthResult> LoginAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            return AuthResult.Failure("El usuario y la contraseña son obligatorios.");
        }

        var user = await users.FindByUsernameAsync(username.Trim(), cancellationToken);
        if (user is null || !user.IsActive || !passwordHasher.Verify(password, user.PasswordHash))
        {
            return AuthResult.Failure("Usuario o contraseña inválidos.");
        }

        var currentUser = new CurrentUser(user.Id, user.Username, user.DisplayName, user.Role?.Name.ToString() ?? string.Empty);
        currentSession.SignIn(currentUser);
        return AuthResult.Success(currentUser);
    }
}
