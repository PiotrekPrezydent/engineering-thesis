namespace Dara.Api.Authentication;

// clients whose earlier sign-in ended while its access token may still be valid: a login code signed in another copy of
// the app, the client signed out, or a refresh token came back a second time. The jwt check refuses the tokens of a
// sign-in from before the end, the tokens of a later one work. AuthEndpoints adds a client, EndedSessionsWarmup after a
// restart
public class EndedSignInsRegistry
{
    private readonly RecentMoments _ended;

    public EndedSignInsRegistry(JwtOptions jwt, TimeProvider timeProvider)
    {
        _ended = new RecentMoments(jwt.AccessTokenLifetime, timeProvider);
    }

    public void Add(Guid clientId, DateTime endedAt)
    {
        _ended.Add(clientId, endedAt);
    }

    public bool IsEnded(Guid clientId, DateTime signedInAt)
    {
        return signedInAt < _ended.Find(clientId);
    }
}
