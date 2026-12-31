using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Identity;

// the accounts this client sees, with their visible clients: the ids for invitations and access come from here
public sealed class UserCommands(DaraClient client, IdentityPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("users", "users", "the accounts this client sees", ListAsync),
        new("user show", "user show <userId>", "one account with the clients this client sees", ShowAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintUsers((await client.Api.Users.ListAsync(cancellationToken)).Items);
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var userId = arguments.RequiredGuid("userId");
        arguments.End();
        printer.PrintUser(await client.Api.Users.GetAsync(userId, cancellationToken));
    }
}
