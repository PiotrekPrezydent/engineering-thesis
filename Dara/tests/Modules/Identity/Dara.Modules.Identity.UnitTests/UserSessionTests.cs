using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Domain.UserSessions.Rules;
using Dara.Modules.Identity.Domain.Users;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.UnitTests;

// the refresh token rules of the session of a client with tokens, which starts signed in with the registration of the
// client, and the kinds of sessions
public class UserSessionTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly UserId UserId = new(Guid.NewGuid());

    private static UserSession Start(string tokenHash, DateTime now)
    {
        return UserSession.StartWithTokens(new ClientId(Guid.NewGuid()), UserId, tokenHash, now, Lifetime);
    }

    [Fact]
    public void RefreshUsesUpTheTokenAndIssuesANewOne()
    {
        var session = Start("t1", Now);

        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh("t1", "t2", Now.AddMinutes(1), Lifetime));

        Assert.NotNull(session.Tokens.Single(t => t.TokenHash == "t1").ConsumedAt);
        Assert.True(session.Tokens.Single(t => t.TokenHash == "t2").IsActive(Now.AddMinutes(1)));
        Assert.Equal(Now.AddMinutes(1), session.LastRefreshedAt);
    }

    [Fact]
    public void ReusedTokenEndsTheSession()
    {
        var session = Start("t1", Now);
        session.Refresh("t1", "t2", Now, Lifetime);

        Assert.Equal(RefreshOutcome.Reused, session.Refresh("t1", "t3", Now, Lifetime));

        Assert.True(session.IsEnded);
        Assert.NotNull(session.Tokens.Single(t => t.TokenHash == "t2").RevokedAt);
        Assert.Equal(RefreshOutcome.Revoked, session.Refresh("t2", "t4", Now, Lifetime));
        Assert.DoesNotContain(session.Tokens, t => t.TokenHash == "t3" || t.TokenHash == "t4");
    }

    // every new token gets the full lifetime, so the session lives 30 days from the last refresh
    [Fact]
    public void TokenExpiresThirtyDaysAfterItWasIssued()
    {
        var session = Start("t1", Now);
        var second = Now + Lifetime - TimeSpan.FromTicks(1);
        var third = second + Lifetime - TimeSpan.FromTicks(1);

        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh("t1", "t2", second, Lifetime));
        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh("t2", "t3", third, Lifetime));
        Assert.Equal(RefreshOutcome.Expired, session.Refresh("t3", "t4", third + Lifetime, Lifetime));
        Assert.DoesNotContain(session.Tokens, t => t.TokenHash == "t4");
    }

    [Fact]
    public void SignOutRevokesTheTokensAndARepeatedOneChangesNothing()
    {
        var session = Start("t1", Now);

        session.SignOut(Now);
        session.SignOut(Now.AddMinutes(1));

        Assert.Equal(Now, session.EndedAt);
        Assert.Equal(RefreshOutcome.Revoked, session.Refresh("t1", "t2", Now, Lifetime));
    }

    [Fact]
    public void UnknownTokenIsInvalid()
    {
        var session = Start("t1", Now);

        Assert.Equal(RefreshOutcome.Invalid, session.Refresh("other", "t2", Now, Lifetime));
        Assert.False(session.IsEnded);
    }

    // the active token and the newest used ones stay; a very old token is Invalid, not Reused
    [Fact]
    public void OnlyTheNewestUsedTokensAreKept()
    {
        var session = Start("t0", Now);
        for (var i = 1; i <= 8; i++)
            session.Refresh($"t{i - 1}", $"t{i}", Now.AddMinutes(i), Lifetime);

        Assert.Equal(UserSession.InactiveTokensKept + 1, session.Tokens.Count);
        Assert.Single(session.Tokens, t => t.IsActive(Now.AddMinutes(8)));
        Assert.Equal(RefreshOutcome.Invalid, session.Refresh("t0", "x", Now.AddMinutes(9), Lifetime));
        Assert.Equal(RefreshOutcome.Reused, session.Refresh("t7", "y", Now.AddMinutes(9), Lifetime));
    }

    // the app was copied to another computer: only the last copy stays signed in
    [Fact]
    public void SignInEndsTheTokensOfTheEarlierCopy()
    {
        var session = Start("t1", Now);

        session.SignIn("t2", Now.AddMinutes(1), Lifetime);

        Assert.Equal(RefreshOutcome.Revoked, session.Refresh("t1", "x", Now.AddMinutes(2), Lifetime));
        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh("t2", "t3", Now.AddMinutes(2), Lifetime));
    }

    [Fact]
    public void SignInOpensASignedOutSessionAgain()
    {
        var session = Start("t1", Now);
        session.SignOut(Now);

        session.SignIn("t2", Now.AddMinutes(1), Lifetime);

        Assert.False(session.IsEnded);
        Assert.Equal(RefreshOutcome.Revoked, session.Refresh("t1", "x", Now.AddMinutes(2), Lifetime));
        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh("t2", "t3", Now.AddMinutes(2), Lifetime));
    }

    [Fact]
    public void RevokedSessionEndsOnceAndCannotSignInAgain()
    {
        var session = Start("t1", Now);

        session.Revoke(Now);
        session.Revoke(Now.AddMinutes(1));

        Assert.Equal(Now, session.RevokedAt);
        Assert.Equal(RefreshOutcome.Revoked, session.Refresh("t1", "t2", Now, Lifetime));
        AssertBroken<ClientMustNotBeRevokedRule>(() => session.SignIn("t2", Now, Lifetime));
    }

    [Fact]
    public void SessionWithTokensTakesNoSignInOfTheBrowser()
    {
        var session = Start("t1", Now);

        AssertBroken<SessionMustMatchSignInModeRule>(() => session.StartPanelSignIn(Now, Lifetime));

        Assert.Empty(session.PanelSignIns);
        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh("t1", "t2", Now, Lifetime));
    }

    [Fact]
    public void PanelSessionTakesNoTokenAndNoRevocation()
    {
        var session = UserSession.StartPanel(new ClientId(Guid.NewGuid()), UserId, Now);
        // a sign-in with a token opens an ended session, so the refused one must leave the end as it is
        session.SignOut(Now);

        AssertBroken<SessionMustMatchSignInModeRule>(() => session.SignIn("t1", Now.AddMinutes(1), Lifetime));
        AssertBroken<SessionMustMatchSignInModeRule>(() => session.Revoke(Now.AddMinutes(1)));

        Assert.Equal(Now, session.EndedAt);
        Assert.False(session.IsRevoked);
        Assert.Empty(session.Tokens);
    }
}
