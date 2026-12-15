using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;

namespace Dara.Clients.Cli.Commands.Identity;

// the accounts this client sees, with their visible clients: the ids for as come from here
public sealed class UserCommands(ActingContext acting, IdentityPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("users", "users", "the accounts this client sees", ListAsync),
        new("user show", "user show <userId>", "one account with the clients this client sees", ShowAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintUsers((await acting.Api.Users.ListAsync(cancellationToken)).Items);
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var userId = arguments.RequiredGuid("userId");
        arguments.End();
        printer.PrintUser(await acting.Api.Users.GetAsync(userId, cancellationToken));
    }
}
