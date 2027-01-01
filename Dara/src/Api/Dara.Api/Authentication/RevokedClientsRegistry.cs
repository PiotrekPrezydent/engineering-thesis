namespace Dara.Api.Authentication;

// clients revoked while their access token may still be valid: the jwt check refuses them at once, over http and for
// a new hub connection. The endpoint of the revoke adds a client, HubDisconnect again after ClientRevoked,
// EndedSessionsWarmup after a restart; an entry lives until the last token of the client has expired
// (Jwt:AccessTokenLifetime after the revocation)
public class RevokedClientsRegistry
{
    private readonly RecentMoments _revoked;
    private readonly TimeProvider _timeProvider;

    public RevokedClientsRegistry(JwtOptions jwt, TimeProvider timeProvider)
    {
        _revoked = new RecentMoments(jwt.AccessTokenLifetime, timeProvider);
        _timeProvider = timeProvider;
    }

    public void Add(Guid clientId)
    {
        Add(clientId, _timeProvider.GetUtcNow().UtcDateTime);
    }

    public void Add(Guid clientId, DateTime revokedAt)
    {
        _revoked.Add(clientId, revokedAt);
    }

    public bool IsRevoked(Guid clientId)
    {
        return _revoked.Find(clientId) != null;
    }
}
