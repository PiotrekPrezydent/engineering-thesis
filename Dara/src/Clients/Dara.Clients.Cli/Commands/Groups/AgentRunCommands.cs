using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Groups;

// the agent runs this client may read; only the author approves or rejects a plan, the owner of the group also
// cancels a run
public sealed class AgentRunCommands(DaraClient client, AgentRunPrinter printer, ConsoleOutput output) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("runs", "runs [--group groupId] [--cursor c] [--limit n]",
            "the agent runs this client may read, the newest first; the cursor reads the older page", ListAsync),
        new("run show", "run show <agentRunId>", "an agent run with the steps of its plan", ShowAsync) { Aliases = ["ar"] },
        new("run approve", "run approve <agentRunId>", "approves the plan of an agent run, its steps start", ApproveAsync)
        {
            Aliases = ["ap"]
        },
        new("run reject", "run reject <agentRunId>", "rejects the plan of an agent run, nothing runs", RejectAsync)
        {
            Aliases = ["rj"]
        },
        new("run cancel", "run cancel <agentRunId>", "stops a run of this client or of a group it owns: the device is told to stop its step, the later steps never run",
            CancelAsync)
        {
            Aliases = ["cr"]
        }
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.GuidOption("group");
        var cursor = arguments.Option("cursor");
        var limit = arguments.Int("limit");
        arguments.End();
        var page = await client.Api.AgentRuns.ListAsync(groupId, cursor, limit, cancellationToken);
        printer.PrintRuns(page.Items, page.NextCursor, groupId);
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var agentRunId = arguments.RequiredGuid("agentRunId");
        arguments.End();
        var run = await client.Api.AgentRuns.GetAsync(agentRunId, cancellationToken);
        if (run is null)
            output.Line($"agent run {agentRunId} does not exist or this client may not read it");
        else
            printer.PrintRun(run, client.ClientId);
    }

    private async Task ApproveAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var agentRunId = arguments.RequiredGuid("agentRunId");
        arguments.End();
        await client.Api.AgentRuns.ApproveAsync(agentRunId, cancellationToken);
        output.Line($"plan of agent run {agentRunId} approved: run show {agentRunId}");
    }

    private async Task RejectAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var agentRunId = arguments.RequiredGuid("agentRunId");
        arguments.End();
        await client.Api.AgentRuns.RejectAsync(agentRunId, cancellationToken);
        output.Line($"plan of agent run {agentRunId} rejected");
    }

    private async Task CancelAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var agentRunId = arguments.RequiredGuid("agentRunId");
        arguments.End();
        await client.Api.AgentRuns.CancelAsync(agentRunId, cancellationToken);
        output.Line($"agent run {agentRunId} cancelled: run show {agentRunId}");
    }
}
