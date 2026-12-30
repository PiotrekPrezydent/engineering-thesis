using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Identity;

// the account of this client
public sealed class AccountCommands(DaraClient client, IdentityPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("account", "account", "the login and the e-mail of the account", ShowAsync)
    ];

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintAccount(await client.Api.Account.GetAsync(cancellationToken));
    }
}
