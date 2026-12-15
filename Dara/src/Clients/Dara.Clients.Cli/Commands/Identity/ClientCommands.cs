using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;

namespace Dara.Clients.Cli.Commands.Identity;

// the clients of the account: lists, renames, revokes and the codes that register or sign in a client
public sealed class ClientCommands(ActingContext acting, ConsolePrompt prompt, IdentityPrinter printer, ConsoleOutput output)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("clients", "clients [--revoked]", "the clients of the account, with --revoked also the revoked ones", ListAsync),
        new("client me", "client me", "this client (or the client of as)", MeAsync),
        new("client show", "client show <clientId>", "one client of the account", ShowAsync),
        new("client rename", "client rename <clientId> <name>", "renames a client; the name may have spaces", RenameAsync),
        new("client revoke", "client revoke <clientId> [--yes]", "revokes a client: its session ends and it cannot sign in again",
            RevokeAsync),
        new("client register-code", "client register-code", "a registration code for a new client of the account",
            RegistrationCodeAsync),
        new("client login-code", "client login-code <clientId>", "a login code that signs in a client registered before",
            LoginCodeAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var revoked = arguments.Flag("revoked");
        arguments.End();
        printer.PrintClients((await acting.Api.Clients.ListAsync(revoked, cancellationToken)).Items);
    }

    private async Task MeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintClient(await acting.Api.Clients.GetMeAsync(cancellationToken));
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var clientId = arguments.RequiredGuid("clientId");
        arguments.End();
        printer.PrintClient(await acting.Api.Clients.GetAsync(clientId, cancellationToken));
    }

    private async Task RenameAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var clientId = arguments.RequiredGuid("clientId");
        var name = arguments.Rest("name");
        await acting.Api.Clients.RenameAsync(clientId, name, cancellationToken);
        output.Line($"client {clientId} renamed to {name}");
    }

    private async Task RevokeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var yes = arguments.Flag("yes");
        var clientId = arguments.RequiredGuid("clientId");
        arguments.End();
        if (!await prompt.ConfirmAsync($"revoke client {clientId}", yes, cancellationToken))
            return;

        await acting.Api.Clients.RevokeAsync(clientId, cancellationToken);
        output.Line($"client {clientId} revoked");
    }

    private async Task RegistrationCodeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintCode("registration", await acting.Api.Clients.CreateRegistrationCodeAsync(cancellationToken));
    }

    private async Task LoginCodeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var clientId = arguments.RequiredGuid("clientId");
        arguments.End();
        printer.PrintCode("login", await acting.Api.Clients.IssueLoginCodeAsync(clientId, cancellationToken));
    }
}
