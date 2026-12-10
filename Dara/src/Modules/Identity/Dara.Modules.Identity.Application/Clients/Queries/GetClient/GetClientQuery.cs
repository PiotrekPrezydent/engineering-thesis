using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Domain.Clients;

namespace Dara.Modules.Identity.Application.Clients.Queries.GetClient;

// any client, a revoked one too; null when there is no such client
public record GetClientQuery(Guid ClientId) : IQuery<ClientDto?>;
