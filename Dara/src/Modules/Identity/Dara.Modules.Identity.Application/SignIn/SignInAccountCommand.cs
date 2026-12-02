using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.SignIn;

// a sign-in of the account panel with the password; the host keeps the session id in a cookie
public record SignInAccountCommand(string Login, string Password) : ICommand<AccountSignInResult>;
