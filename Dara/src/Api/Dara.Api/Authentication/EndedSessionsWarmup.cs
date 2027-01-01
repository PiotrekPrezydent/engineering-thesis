using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients.Queries.GetRecentlyRevokedClients;
using Dara.Modules.Identity.Application.UserSessions.Queries.GetRecentlyEndedSignIns;

namespace Dara.Api.Authentication;

// fills RevokedClientsRegistry and EndedSignInsRegistry when the host starts, before it takes requests: a client revoked
// or an earlier copy of it signed out shortly before a restart does not come back with its still valid access token
public sealed class EndedSessionsWarmup : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RevokedClientsRegistry _revokedClients;
    private readonly EndedSignInsRegistry _endedSignIns;
    private readonly JwtOptions _jwt;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<EndedSessionsWarmup> _logger;

    public EndedSessionsWarmup(IServiceScopeFactory scopeFactory, RevokedClientsRegistry revokedClients,
        EndedSignInsRegistry endedSignIns, JwtOptions jwt, TimeProvider timeProvider, ILogger<EndedSessionsWarmup> logger)
    {
        _scopeFactory = scopeFactory;
        _revokedClients = revokedClients;
        _endedSignIns = endedSignIns;
        _jwt = jwt;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var since = _timeProvider.GetUtcNow().UtcDateTime - _jwt.AccessTokenLifetime;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityModule>();
        var revoked = await identity.ExecuteQueryAsync<GetRecentlyRevokedClientsQuery, List<(Guid ClientId, DateTime RevokedAt)>>(
            new GetRecentlyRevokedClientsQuery(since));

        foreach (var (clientId, revokedAt) in revoked)
            _revokedClients.Add(clientId, revokedAt);

        var ended = await identity.ExecuteQueryAsync<GetRecentlyEndedSignInsQuery, List<(Guid ClientId, DateTime EndedAt)>>(
            new GetRecentlyEndedSignInsQuery(since));

        foreach (var (clientId, endedAt) in ended)
            _endedSignIns.Add(clientId, endedAt);

        _logger.LogInformation("{Count} recently revoked client(s) refused until their tokens expire, {SignInCount} client(s) signed in or out lately",
            revoked.Count, ended.Count);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
