using System.Collections.Concurrent;

namespace Dara.Api.Authentication;

// one moment per client, kept only while an access token issued before it can still be valid (Jwt:AccessTokenLifetime)
internal sealed class RecentMoments
{
    private readonly ConcurrentDictionary<Guid, DateTime> _moments = new();
    private readonly TimeSpan _tokenLifetime;
    private readonly TimeProvider _timeProvider;

    public RecentMoments(TimeSpan tokenLifetime, TimeProvider timeProvider)
    {
        _tokenLifetime = tokenLifetime;
        _timeProvider = timeProvider;
    }

    // the latest moment wins, whatever the order of the calls
    public void Add(Guid clientId, DateTime moment)
    {
        _moments.AddOrUpdate(clientId, moment, (_, known) => known > moment ? known : moment);

        foreach (var entry in _moments)
        {
            if (IsExpired(entry.Value))
                _moments.TryRemove(entry);
        }
    }

    public DateTime? Find(Guid clientId)
    {
        return _moments.TryGetValue(clientId, out var moment) && !IsExpired(moment) ? moment : null;
    }

    private bool IsExpired(DateTime moment)
    {
        return moment + _tokenLifetime <= _timeProvider.GetUtcNow().UtcDateTime;
    }
}
