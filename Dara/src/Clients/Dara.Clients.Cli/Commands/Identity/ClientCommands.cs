using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Identity;

// the clients of the account
public sealed class ClientCommands(DaraClient client, IdentityPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("clients", "clients [--revoked]", "the clients of the account, with --revoked also the revoked ones", ListAsync),
        new("client me", "client me", "this client", MeAsync),
        new("client show", "client show <clientId>", "one client of the account", ShowAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var revoked = arguments.Flag("revoked");
        arguments.End();
        printer.PrintClients((await client.Api.Clients.ListAsync(revoked, cancellationToken)).Items);
    }

    private async Task MeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintClient(await client.Api.Clients.GetMeAsync(cancellationToken));
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var clientId = arguments.RequiredGuid("clientId");
        arguments.End();
        printer.PrintClient(await client.Api.Clients.GetAsync(clientId, cancellationToken));
    }
}
