using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.UnitTests;

// the sign-ins of browsers in the session of the main client: each valid until a sign-out or 30 days without use
public class PanelSignInTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(30);
    private static readonly UserId UserId = new(Guid.NewGuid());

    private static UserSession NewPanelSession()
    {
        return UserSession.StartPanel(new ClientId(Guid.NewGuid()), UserId, Now);
    }

    [Fact]
    public void EveryUseMovesTheIdleLifetimeOn()
    {
        var session = NewPanelSession();
        var signIn = session.StartPanelSignIn(Now, IdleLifetime);

        Assert.True(session.UsePanelSignIn(signIn.Id, Now.AddDays(29), IdleLifetime));
        Assert.True(session.UsePanelSignIn(signIn.Id, Now.AddDays(58), IdleLifetime));
        Assert.Equal(Now.AddDays(58), signIn.LastUsedAt);
    }

    [Fact]
    public void SignInNotUsedForThirtyDaysIsNotValid()
    {
        var session = NewPanelSession();
        var used = session.StartPanelSignIn(Now, IdleLifetime);
        var forgotten = session.StartPanelSignIn(Now, IdleLifetime);

        Assert.True(session.UsePanelSignIn(used.Id, Now + IdleLifetime - TimeSpan.FromTicks(1), IdleLifetime));
        Assert.False(session.UsePanelSignIn(forgotten.Id, Now + IdleLifetime, IdleLifetime));
        Assert.Equal(Now, forgotten.LastUsedAt);
    }

    // most requests of the panel write nothing
    [Fact]
    public void UseIsSavedAtMostOncePerInterval()
    {
        var interval = TimeSpan.FromMinutes(5);
        var session = NewPanelSession();
        var signIn = session.StartPanelSignIn(Now, IdleLifetime);

        Assert.True(session.UsePanelSignIn(signIn.Id, Now + interval - TimeSpan.FromTicks(1), IdleLifetime, interval));
        Assert.Equal(Now, signIn.LastUsedAt);

        Assert.True(session.UsePanelSignIn(signIn.Id, Now + interval, IdleLifetime, interval));
        Assert.Equal(Now + interval, signIn.LastUsedAt);
    }

    [Fact]
    public void SignedOutSignInIsNotValidAndARepeatedSignOutChangesNothing()
    {
        var session = NewPanelSession();
        var signIn = session.StartPanelSignIn(Now, IdleLifetime);

        session.SignOutPanelSignIn(signIn.Id, Now);
        session.SignOutPanelSignIn(signIn.Id, Now.AddMinutes(1));

        Assert.Equal(Now, signIn.EndedAt);
        Assert.False(session.UsePanelSignIn(signIn.Id, Now.AddMinutes(2), IdleLifetime));
    }

    // several browsers act as one main client; a sign-out of one leaves the others
    [Fact]
    public void BrowsersSignInApartAndOldSignInsGoWithTheNextOne()
    {
        var session = NewPanelSession();
        var first = session.StartPanelSignIn(Now, IdleLifetime);
        var second = session.StartPanelSignIn(Now, IdleLifetime);

        session.SignOutPanelSignIn(first.Id, Now.AddMinutes(1));

        Assert.True(session.UsePanelSignIn(second.Id, Now.AddMinutes(2), IdleLifetime));
        var third = session.StartPanelSignIn(Now.AddMinutes(3), IdleLifetime);
        Assert.Equal([second.Id, third.Id], session.PanelSignIns.Select(s => s.Id));
    }

    // the sign-ins of the panel leave the session itself as it is, so parallel requests do not conflict
    [Fact]
    public void SignInsDoNotChangeTheSessionItself()
    {
        var session = NewPanelSession();

        var signIn = session.StartPanelSignIn(Now, IdleLifetime);
        session.UsePanelSignIn(signIn.Id, Now.AddMinutes(1), IdleLifetime);
        session.SignOutPanelSignIn(signIn.Id, Now.AddMinutes(2));

        Assert.Equal(SessionMode.Panel, session.Mode);
        Assert.Equal(Now, session.LastRefreshedAt);
        Assert.Null(session.EndedAt);
    }

    [Fact]
    public void UnknownSignInIsNotTakenForAnotherOneOfTheSession()
    {
        var session = NewPanelSession();
        var signIn = session.StartPanelSignIn(Now, IdleLifetime);
        var unknown = new PanelSignInId(Guid.NewGuid());

        Assert.False(session.UsePanelSignIn(unknown, Now.AddMinutes(1), IdleLifetime));
        session.SignOutPanelSignIn(unknown, Now.AddMinutes(1));

        Assert.Equal(Now, signIn.LastUsedAt);
        Assert.True(session.UsePanelSignIn(signIn.Id, Now.AddMinutes(2), IdleLifetime));
    }

    [Fact]
    public void SigningOutTheOtherSignInsKeepsTheGivenOne()
    {
        var session = NewPanelSession();
        var kept = session.StartPanelSignIn(Now, IdleLifetime);
        var other = session.StartPanelSignIn(Now, IdleLifetime);

        session.SignOutOtherPanelSignIns(kept.Id, Now.AddMinutes(1));

        Assert.True(session.UsePanelSignIn(kept.Id, Now.AddMinutes(2), IdleLifetime));
        Assert.False(session.UsePanelSignIn(other.Id, Now.AddMinutes(2), IdleLifetime));
        Assert.Equal(Now.AddMinutes(1), other.EndedAt);
    }
}
