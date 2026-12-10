using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Results;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignInClient;

// an existing client signs in only with the one-time code the account panel issued for it, never with the password
public record SignInClientCommand(string Code) : ICommand<ClientTokensResult>;
