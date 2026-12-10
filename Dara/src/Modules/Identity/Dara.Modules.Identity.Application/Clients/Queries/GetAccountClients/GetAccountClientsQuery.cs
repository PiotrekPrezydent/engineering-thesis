using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;

// every client of the account with the main one, oldest first
public record GetAccountClientsQuery(Guid UserId, bool IncludeRevoked) : IQuery<List<ClientDto>>;
