namespace VeterinaryApp.Application.Auth;

public interface ICurrentSession
{
    CurrentUser? User { get; }
    bool IsAuthenticated { get; }
    void SignIn(CurrentUser user);
    void SignOut();
}
