using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.SignIn;

// an existing client signs in only with the one-time code the account panel issued for it, never with the password
public record SignInClientCommand(string Code) : ICommand<ClientTokensResult>;
