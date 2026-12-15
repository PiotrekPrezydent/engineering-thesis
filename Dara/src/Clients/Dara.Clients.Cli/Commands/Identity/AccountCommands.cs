using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;

namespace Dara.Clients.Cli.Commands.Identity;

// the account of the client (or of the client of as); the password is only asked for, never typed in the command
public sealed class AccountCommands(ActingContext acting, ConsolePrompt prompt, IdentityPrinter printer, ConsoleOutput output)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("account", "account", "the login and the e-mail of the account", ShowAsync),
        new("account email", "account email <newEmail>", "changes the e-mail of the account; asks for the current password",
            ChangeEmailAsync)
    ];

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintAccount(await acting.Api.Account.GetAsync(cancellationToken));
    }

    private async Task ChangeEmailAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var email = arguments.RequiredText("newEmail");
        arguments.End();
        var password = await prompt.ReadSecretAsync("current password", cancellationToken);
        await acting.Api.Account.ChangeEmailAsync(password, email, cancellationToken);
        output.Line($"the e-mail of the account is now {email}");
    }
}
