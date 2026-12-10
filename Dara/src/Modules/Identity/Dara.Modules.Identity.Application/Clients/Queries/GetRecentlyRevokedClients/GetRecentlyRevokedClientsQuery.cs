using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Domain.Clients;

namespace Dara.Modules.Identity.Application.Clients.Queries.GetRecentlyRevokedClients;

// clients whose access token may still be valid, so the host refuses them after a restart too
public record GetRecentlyRevokedClientsQuery(DateTime Since) : IQuery<List<(Guid ClientId, DateTime RevokedAt)>>;
