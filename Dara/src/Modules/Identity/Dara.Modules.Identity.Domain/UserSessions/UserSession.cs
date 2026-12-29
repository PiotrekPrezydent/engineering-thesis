using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;
using Dara.Modules.Identity.Domain.UserSessions.RefreshTokens;
using Dara.Modules.Identity.Domain.UserSessions.Rules;

namespace Dara.Modules.Identity.Domain.UserSessions;

// the session of one client, started with the client: a client registered with a code has refresh tokens (rotation on
// every refresh, the full lifetime for every new token, a short grace for the token before the current one, the end of
// the session when any other used token comes back), the main client has the sign-ins of its browsers (a cookie each, an
// idle lifetime); refusals are results, not exceptions, because a change of state (an ended session) must be saved and
// the unit of work saves nothing after an exception; a separate aggregate from Client for its concurrency token: every
// change of the tokens also changes the session itself, so of two parallel refreshes with one token only one is saved,
// while the sign-ins of the panel change only their own rows and never conflict
public class UserSession : Entity, IAggregateRoot
{
    // used and revoked tokens kept to recognize a reuse; older ones are removed, so a very old token is Invalid
    public const int InactiveTokensKept = 5;

    private readonly List<RefreshToken> _tokens = new();
    private readonly List<PanelSignIn> _panelSignIns = new();

    public UserSessionId Id { get; private set; }
    public ClientId ClientId { get; private set; }
    public UserId UserId { get; private set; }
    public SessionMode Mode { get; private set; }
    public DateTime CreatedAt { get; private set; }
    // tokens: the last one issued. Nothing reads it, but it must stay: a new token has a row of its own, and only this
    // change writes the row of the session, so its concurrency token stops the second of two parallel refreshes
    public DateTime LastRefreshedAt { get; private set; }
    // tokens: sign-out, revocation or a reused token
    public DateTime? EndedAt { get; private set; }
    // tokens: the client was revoked in its account; the session cannot sign in again
    public DateTime? RevokedAt { get; private set; }

    public IReadOnlyCollection<RefreshToken> Tokens => _tokens.AsReadOnly();

    public IReadOnlyCollection<PanelSignIn> PanelSignIns => _panelSignIns.AsReadOnly();

    public bool IsEnded => EndedAt != null;

    public bool IsRevoked => RevokedAt != null;

    // ef core fills the properties
#pragma warning disable CS8618
    private UserSession() { }
#pragma warning restore CS8618

    private UserSession(ClientId clientId, UserId userId, SessionMode mode, DateTime now)
    {
        Id = new UserSessionId(Guid.NewGuid());
        ClientId = clientId;
        UserId = userId;
        Mode = mode;
        CreatedAt = now;
        LastRefreshedAt = now;
    }

    // the registration of a client gives its first refresh token at once, of either kind
    public static UserSession StartWithTokens(ClientId clientId, UserId userId, string tokenHash, DateTime now, TimeSpan lifetime)
    {
        var session = new UserSession(clientId, userId, SessionMode.Tokens, now);
        session.IssueToken(tokenHash, now, lifetime);
        return session;
    }

    // created with the main client of a new account, without any sign-in
    public static UserSession StartPanel(ClientId clientId, UserId userId, DateTime now)
    {
        return new UserSession(clientId, userId, SessionMode.Panel, now);
    }

    // after a login code of the panel: the tokens of the earlier copy of the app end and a signed-out
    // session opens again; Client refuses the code of a revoked client, so a revoked session here is a bug of the
    // caller
    public void SignIn(string tokenHash, DateTime now, TimeSpan lifetime)
    {
        CheckRule(new SessionMustMatchSignInModeRule(Mode, SessionMode.Tokens));
        CheckRule(new ClientMustNotBeRevokedRule(IsRevoked));

        RevokeActiveTokens(now);
        EndedAt = null;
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

    // tokens; a repeated sign-out changes nothing
    public void SignOut(DateTime now)
    {
        if (IsEnded)
            return;

        End(now);
    }

    // tokens; a repeated revocation changes nothing
    public void Revoke(DateTime now)
    {
        CheckRule(new SessionMustMatchSignInModeRule(Mode, SessionMode.Tokens));
        if (IsRevoked)
            return;

        RevokedAt = now;
        SignOut(now);
    }

    // the panel, after the password: every sign-in is a new one (another browser); ended and idle sign-ins go here
    public PanelSignIn StartPanelSignIn(DateTime now, TimeSpan idleLifetime)
    {
        CheckRule(new SessionMustMatchSignInModeRule(Mode, SessionMode.Panel));

        _panelSignIns.RemoveAll(s => s.IsEnded || s.IsIdle(now, idleLifetime));

        var signIn = PanelSignIn.Start(now);
        _panelSignIns.Add(signIn);
        return signIn;
    }

    // false when the sign-in is unknown, ended or idle; a valid use moves its idle lifetime on, at most
    // once per interval
    public bool UsePanelSignIn(PanelSignInId signInId, DateTime now, TimeSpan idleLifetime, TimeSpan interval = default)
    {
        var signIn = _panelSignIns.FirstOrDefault(s => s.Id == signInId);
        return signIn != null && signIn.Use(now, idleLifetime, interval);
    }

    // an unknown sign-in is left as it is; a repeated sign-out changes nothing
    public void SignOutPanelSignIn(PanelSignInId signInId, DateTime now)
    {
        _panelSignIns.FirstOrDefault(s => s.Id == signInId)?.SignOut(now);
    }

    // the panel, after a change of the password: every other browser must sign in again, the given one stays
    public void SignOutOtherPanelSignIns(PanelSignInId keptSignInId, DateTime now)
    {
        foreach (var signIn in _panelSignIns.Where(s => s.Id != keptSignInId))
            signIn.SignOut(now);
    }

    private void IssueToken(string tokenHash, DateTime now, TimeSpan lifetime)
    {
        CheckRule(new SessionMustMatchSignInModeRule(Mode, SessionMode.Tokens));

        _tokens.Add(RefreshToken.Create(tokenHash, now, lifetime));
        LastRefreshedAt = now;
        RemoveOldTokens(now);
    }

    // a sign-out, a revocation and a new sign-in also end the grace, so no earlier token comes back after them
    private void RevokeActiveTokens(DateTime now)
    {
        EndGraceOfTokens();
        foreach (var token in _tokens.Where(t => t.ConsumedAt == null && t.RevokedAt == null))
            token.Revoke(now);
    }

    private void EndGraceOfTokens()
    {
        foreach (var token in _tokens)
            token.EndGrace();
    }

    private void End(DateTime now)
    {
        RevokeActiveTokens(now);
        EndedAt = now;
    }

    // active tokens stay, expired ones go, of the used and revoked ones the newest few stay
    private void RemoveOldTokens(DateTime now)
    {
        var removed = _tokens.Where(t => t.IsExpired(now)).ToList();
        removed.AddRange(_tokens
            .Where(t => !t.IsExpired(now) && !t.IsActive(now))
            .OrderByDescending(t => t.IssuedAt)
            .Skip(InactiveTokensKept));

        foreach (var token in removed)
            _tokens.Remove(token);
    }
}
