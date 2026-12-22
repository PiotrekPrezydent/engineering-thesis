using System.Collections.Concurrent;

namespace Dara.Api.Authentication;

// clients revoked while their access token may still be valid: the jwt check refuses them at once, over http and for
// a new hub connection. The endpoint of the revoke adds a client, HubDisconnect again after ClientRevoked,
// RevokedClientsWarmup after a restart; an entry lives until the last token of the client has expired
// (Jwt:AccessTokenLifetime after the revocation)
public class RevokedClientsRegistry
{
    private readonly ConcurrentDictionary<Guid, DateTime> _revoked = new();
    private readonly TimeSpan _tokenLifetime;
    private readonly TimeProvider _timeProvider;

    public RevokedClientsRegistry(JwtOptions jwt, TimeProvider timeProvider)
    {
        _tokenLifetime = jwt.AccessTokenLifetime;
        _timeProvider = timeProvider;
    }

    public void Add(Guid clientId)
    {
        Add(clientId, _timeProvider.GetUtcNow().UtcDateTime);
    }

    public void Add(Guid clientId, DateTime revokedAt)
    {
        _revoked[clientId] = revokedAt;
        RemoveExpired();
    }

    public bool IsRevoked(Guid clientId)
    {
        if (!_revoked.TryGetValue(clientId, out var revokedAt))
            return false;

        if (IsExpired(revokedAt))
        {
            _revoked.TryRemove(clientId, out _);
            return false;
        }

        return true;
    }

    private void RemoveExpired()
    {
        foreach (var (clientId, revokedAt) in _revoked)
        {
            if (IsExpired(revokedAt))
                _revoked.TryRemove(clientId, out _);
        }
    }

    // no token issued before the revocation is valid any more
    private bool IsExpired(DateTime revokedAt)
    {
        return revokedAt + _tokenLifetime <= _timeProvider.GetUtcNow().UtcDateTime;
    }
}
