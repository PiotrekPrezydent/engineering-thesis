using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Identity.Application.Account;

// the panel: its own account; null for an unknown account
public record GetAccountQuery(Guid UserId) : IQuery<AccountDto?>;
