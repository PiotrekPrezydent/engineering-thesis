namespace Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;

// one sign-in of a browser into the account panel with the password; its id lives in the cookie of the panel and the
// server checks it on every request, so a sign-out works at once; a panel may have several (several browsers), all
// acting as the main client of the account
public class PanelSignIn : Entity
{
    public PanelSignInId Id { get; private set; }
    public DateTime CreatedAt { get; private set; }
    // the idle lifetime counts from here; the last use may be later by up to the interval of Use
    public DateTime LastUsedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }

    public bool IsEnded => EndedAt != null;

    // ef core fills the properties
#pragma warning disable CS8618
    private PanelSignIn() { }
#pragma warning restore CS8618

    private PanelSignIn(DateTime now)
    {
        Id = new PanelSignInId(Guid.NewGuid());
        CreatedAt = now;
        LastUsedAt = now;
    }

    internal static PanelSignIn Start(DateTime now)
    {
        return new PanelSignIn(now);
    }

    public bool IsIdle(DateTime now, TimeSpan idleLifetime)
    {
        return LastUsedAt + idleLifetime <= now;
    }

    // false when the sign-in ended or was not used for the idle lifetime; a valid use moves the idle lifetime on, but not
    // sooner than the interval after the last move, so most requests change nothing
    internal bool Use(DateTime now, TimeSpan idleLifetime, TimeSpan interval)
    {
        if (IsEnded || IsIdle(now, idleLifetime))
            return false;

        if (now - LastUsedAt >= interval)
            LastUsedAt = now;
        return true;
    }

    // a repeated sign-out changes nothing
    internal void SignOut(DateTime now)
    {
        EndedAt ??= now;
    }
}
