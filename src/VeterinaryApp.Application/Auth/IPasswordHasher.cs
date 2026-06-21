namespace VeterinaryApp.Application.Auth;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool Verify(string password, string encodedHash);
}
