using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Groups;

// a look at tool calls only: the SDK runs the calls of this client and sends their result or rejection itself, so there
// is no command that answers a call
public sealed class ToolCallCommands(DaraClient client, AgentRunPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("calls", "calls", "the tool calls that wait for this client, the oldest first", ListAsync),
        new("call show", "call show <toolCallId>", "one tool call with its arguments and result", ShowAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintAssignedCalls((await client.Api.ToolCalls.GetAssignedAsync(cancellationToken)).Items);
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var toolCallId = arguments.RequiredGuid("toolCallId");
        arguments.End();
        printer.PrintToolCall(await client.Api.ToolCalls.GetAsync(toolCallId, cancellationToken));
    }
}
