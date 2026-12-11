using Dara.Api.Authentication;
using Dara.Api.Hubs.Connections;
using Dara.Contracts.Hub;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs.Delivery;

// what a piece of hub work needs in the worker
public sealed record HubDeliveryContext(
    IHubContext<AppHub, IAppHubClient> Hub,
    ClientConnections Connections,
    RevokedClientsRegistry RevokedClients);
