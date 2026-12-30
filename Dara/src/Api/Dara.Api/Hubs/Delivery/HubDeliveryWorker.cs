using Dara.Api.Authentication;
using Dara.Api.Hubs.Connections;
using Dara.Contracts.Hub;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs.Delivery;

// does the hub work of HubDeliveryQueue one by one; a failed piece is logged and the next one goes on
public sealed class HubDeliveryWorker : BackgroundService
{
    private readonly HubDeliveryQueue _queue;
    private readonly HubDeliveryContext _context;
    private readonly ILogger<HubDeliveryWorker> _logger;

    public HubDeliveryWorker(HubDeliveryQueue queue, IHubContext<AppHub, IAppHubClient> hub, ClientConnections connections,
        RevokedClientsRegistry revokedClients, ILogger<HubDeliveryWorker> logger)
    {
        _queue = queue;
        _context = new HubDeliveryContext(hub, connections, revokedClients);
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var delivery in _queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await delivery.DeliverAsync(_context);
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Hub work {Name} failed", delivery.Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
