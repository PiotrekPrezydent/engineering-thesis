using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions.RefreshTokens;

namespace Dara.Modules.Identity.Domain.UserSessions;

// the refresh tokens of a client registered with a code: rotation on every refresh, the full lifetime for every new token, a
// short grace for the token before the current one, the end of the session when any other used token comes back. Refusals
// are results, not exceptions, because a change of state (an ended session) must be saved and the unit of work saves
// nothing after an exception. A separate aggregate from Client for its concurrency token: every change of the tokens also
// changes the session itself, so of two parallel refreshes with one token only one is saved
public class UserSession : Entity, IAggregateRoot
{
    private readonly List<RefreshToken> _tokens = new();

    public UserSessionId Id { get; private set; }
    public ClientId ClientId { get; private set; }
    public UserId UserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    // the registration or the last login code; the access tokens carry it, so the host can tell those of an earlier copy
    public DateTime SignedInAt { get; private set; }
    // a sign-out, a revocation or a reused token
    public DateTime? EndedAt { get; private set; }
    // the client was revoked in its account; the session cannot sign in again
    public DateTime? RevokedAt { get; private set; }

    public IReadOnlyCollection<RefreshToken> Tokens => _tokens.AsReadOnly();

    public bool IsEnded => EndedAt != null;

    public bool IsRevoked => RevokedAt != null;

    // ef core fills the properties
#pragma warning disable CS8618
    private UserSession() { }
#pragma warning restore CS8618

    private UserSession(ClientId clientId, UserId userId, DateTime now)
    {
        Id = new UserSessionId(Guid.NewGuid());
        ClientId = clientId;
        UserId = userId;
        CreatedAt = now;
        SignedInAt = now;
    }

    // the registration of a client gives its first refresh token at once
    public static UserSession Start(ClientId clientId, UserId userId, string tokenHash, DateTime now, TimeSpan lifetime)
    {
        var session = new UserSession(clientId, userId, now);
        session.IssueToken(tokenHash, now, lifetime);
        return session;
    }

    // after a login code of the panel: the tokens of the earlier copy of the app end and a signed-out
    // session opens again; Client refuses the code of a revoked client, so a revoked session here is a bug of the
    // caller
    public void SignIn(string tokenHash, DateTime now, TimeSpan lifetime)
    {
        CheckRule(new ClientMustNotBeRevokedRule(IsRevoked));

        RevokeTokens(now);
        EndedAt = null;
        SignedInAt = now;
        IssueToken(tokenHash, now, lifetime);
    }

    // a client whose answer got lost still has only the token it sent, so that token works once more within the grace. The
    // new token of the lost answer is used up then and has no grace: when it comes, two copies of the client exist and the
    // session ends, so a stolen token is found out at the next refresh of the other side
    public RefreshOutcome Refresh(string presentedHash, string newHash, DateTime now, TimeSpan lifetime, TimeSpan grace)
    {
        var token = _tokens.FirstOrDefault(t => t.TokenHash == presentedHash);
        if (token == null)
            return RefreshOutcome.Invalid;

        if (IsEnded || token.RevokedAt != null)
            return RefreshOutcome.Revoked;

        var isRepeated = token.IsInGrace(now);
        if (token.ConsumedAt != null && !isRepeated)
        {
            End(now);
            return RefreshOutcome.Reused;
        }

        if (token.IsExpired(now))
            return RefreshOutcome.Expired;

        EndGraceOfTokens();
        foreach (var active in _tokens.Where(t => t.IsActive(now)))
            active.Consume(now);
        if (!isRepeated)
            token.AllowRepeat(now + grace);

        IssueToken(newHash, now, lifetime);
        return RefreshOutcome.Refreshed;
    }

    // a repeated sign-out changes nothing
    public void SignOut(DateTime now)
    {
        if (IsEnded)
            return;

        End(now);
    }

    // a repeated revocation changes nothing
    public void Revoke(DateTime now)
    {
        if (IsRevoked)
            return;

        RevokedAt = now;
        SignOut(now);
    }

    private void IssueToken(string tokenHash, DateTime now, TimeSpan lifetime)
    {
        // a used token stays until it expires: whoever copied it could refresh many times before the client comes back with
        // it, and only a token that is still known here ends the session of both
        _tokens.RemoveAll(t => t.IsExpired(now));
        _tokens.Add(RefreshToken.Create(tokenHash, now, lifetime));
    }

    // the used ones too: an earlier token that comes back after a sign-out or a new sign-in gets nothing, and it says
    // nothing about the tokens given since then, so it must not end them
    private void RevokeTokens(DateTime now)
    {
        EndGraceOfTokens();
        foreach (var token in _tokens)
            token.Revoke(now);
    }

    private void EndGraceOfTokens()
    {
        foreach (var token in _tokens)
            token.EndGrace();
    }

    private void End(DateTime now)
    {
        RevokeTokens(now);
        EndedAt = now;
    }
}
