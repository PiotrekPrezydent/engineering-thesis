namespace Dara.Api.Hubs.Delivery;

// a revoked client: first the registry, so its jwt is refused at once, then its connections are closed; in this
// order the own reconnect loop of a client (sdk, panel) cannot come back in between. The built-in
// WithAutomaticReconnect does not reconnect after an Abort of the server anyway
public sealed record HubDisconnect(Guid ClientId) : HubDelivery(nameof(HubDisconnect))
{
    public override Task DeliverAsync(HubDeliveryContext context)
    {
        context.RevokedClients.Add(ClientId);
        context.Connections.Abort(ClientId);
        return Task.CompletedTask;
    }
}
