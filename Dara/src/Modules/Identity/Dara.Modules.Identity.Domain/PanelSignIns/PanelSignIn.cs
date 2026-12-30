using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.PanelSignIns;

// one sign-in of a browser into the account panel with the password; its id lives in the cookie of the panel and the
// server checks it on every request, so a sign-out works at once. An account may have several (several browsers), each an
// aggregate of its own: nothing that must hold joins them, and all act as the main client of the account
public class PanelSignIn : Entity, IAggregateRoot
{
    public PanelSignInId Id { get; private set; }
    public UserId UserId { get; private set; }
    public ClientId MainClientId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    // the idle lifetime counts from here; the last use may be later by up to the interval of Use
    public DateTime LastUsedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PanelSignIn() { }
#pragma warning restore CS8618

    private PanelSignIn(UserId userId, ClientId mainClientId, DateTime now)
    {
        Id = new PanelSignInId(Guid.NewGuid());
        UserId = userId;
        MainClientId = mainClientId;
        CreatedAt = now;
        LastUsedAt = now;
    }

    // the application has checked the password
    public static PanelSignIn Start(UserId userId, ClientId mainClientId, DateTime now)
    {
        return new PanelSignIn(userId, mainClientId, now);
    }

    // signed out, or not used for the idle lifetime
    public bool IsOver(DateTime now, TimeSpan idleLifetime)
    {
        return EndedAt != null || LastUsedAt + idleLifetime <= now;
    }

    // false when the sign-in is over; a valid use moves the idle lifetime on, but not sooner than the interval after the last
    // move, so most requests change nothing
    public bool Use(DateTime now, TimeSpan idleLifetime, TimeSpan interval)
    {
        if (IsOver(now, idleLifetime))
            return false;

        if (now - LastUsedAt >= interval)
            LastUsedAt = now;
        return true;
    }

    // a repeated sign-out changes nothing
    public void SignOut(DateTime now)
    {
        EndedAt ??= now;
    }
}
