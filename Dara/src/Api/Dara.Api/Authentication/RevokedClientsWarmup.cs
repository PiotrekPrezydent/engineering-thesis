using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients.Queries.GetRecentlyRevokedClients;

namespace Dara.Api.Authentication;

// fills RevokedClientsRegistry when the host starts, before it takes requests: a client revoked shortly before a
// restart does not come back with its still valid access token
public sealed class RevokedClientsWarmup : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RevokedClientsRegistry _registry;
    private readonly JwtOptions _jwt;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RevokedClientsWarmup> _logger;

    public RevokedClientsWarmup(IServiceScopeFactory scopeFactory, RevokedClientsRegistry registry, JwtOptions jwt,
        TimeProvider timeProvider, ILogger<RevokedClientsWarmup> logger)
    {
        _scopeFactory = scopeFactory;
        _registry = registry;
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
            _registry.Add(clientId, revokedAt);

        _logger.LogInformation("{Count} recently revoked client(s) refused until their tokens expire", revoked.Count);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
