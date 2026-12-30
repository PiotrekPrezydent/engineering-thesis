using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.PanelSignIns.Commands.SignInAccount;

// a sign-in of the account panel with the password; the host keeps the id of the sign-in in a cookie
public record SignInAccountCommand(string Login, string Password) : ICommand<AccountSignInResult>;
