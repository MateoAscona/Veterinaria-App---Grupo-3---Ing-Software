using VeterinaryApp.Application.Auth;

namespace VeterinaryApp.Infrastructure.Auth;

public sealed class CurrentSession : ICurrentSession
{
    public CurrentUser? User { get; private set; }
    public bool IsAuthenticated => User is not null;
    public void SignIn(CurrentUser user) => User = user;
    public void SignOut() => User = null;
}
