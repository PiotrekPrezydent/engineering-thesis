using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.UnitTests;

// the sign-in of a browser is valid until a sign-out or 30 days without use
public class PanelSignInTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly PanelSignIn _signIn = PanelSignIn.Start(new UserId(Guid.NewGuid()), new ClientId(Guid.NewGuid()), Now);

    private bool UseAt(DateTime moment)
    {
        return _signIn.Use(moment, IdleLifetime, Interval);
    }

    [Fact]
    public void EveryUseMovesTheIdleLifetimeOn()
    {
        Assert.True(UseAt(Now.AddDays(29)));
        Assert.True(UseAt(Now.AddDays(58)));
        Assert.Equal(Now.AddDays(58), _signIn.LastUsedAt);
    }

    [Fact]
    public void SignInNotUsedForThirtyDaysIsNotValid()
    {
        Assert.False(_signIn.IsOver(Now + IdleLifetime - TimeSpan.FromTicks(1), IdleLifetime));

        Assert.False(UseAt(Now + IdleLifetime));

        Assert.Equal(Now, _signIn.LastUsedAt);
    }

    // most requests of the panel write nothing
    [Fact]
    public void UseIsSavedAtMostOncePerInterval()
    {
        Assert.True(UseAt(Now + Interval - TimeSpan.FromTicks(1)));
        Assert.Equal(Now, _signIn.LastUsedAt);

        Assert.True(UseAt(Now + Interval));
        Assert.Equal(Now + Interval, _signIn.LastUsedAt);
    }

    [Fact]
    public void SignedOutSignInIsNotValidAndARepeatedSignOutChangesNothing()
    {
        _signIn.SignOut(Now);
        _signIn.SignOut(Now.AddMinutes(1));

        Assert.Equal(Now, _signIn.EndedAt);
        Assert.False(UseAt(Now.AddMinutes(2)));
    }
}
