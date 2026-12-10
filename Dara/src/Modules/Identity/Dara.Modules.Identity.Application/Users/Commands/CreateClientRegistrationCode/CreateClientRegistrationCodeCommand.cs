using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Users.Commands.CreateClientRegistrationCode;

// a code for a new client of the account
public record CreateClientRegistrationCodeCommand(Guid UserId) : ICommand<ClientCodeResult>;
