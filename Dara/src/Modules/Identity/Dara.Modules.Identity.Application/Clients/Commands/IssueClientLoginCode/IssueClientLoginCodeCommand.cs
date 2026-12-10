using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Commands.IssueClientLoginCode;

// a code for one of the clients of the account (a copy of the app on another computer)
public record IssueClientLoginCodeCommand(Guid UserId, Guid ClientId) : ICommand<ClientCodeResult>;
