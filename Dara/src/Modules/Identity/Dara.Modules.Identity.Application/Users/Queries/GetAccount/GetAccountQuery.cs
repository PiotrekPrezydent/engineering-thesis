using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;

namespace Dara.Modules.Identity.Application.Users.Queries.GetAccount;

// the panel: its own account; null for an unknown account
public record GetAccountQuery(Guid UserId) : IQuery<AccountDto?>;
