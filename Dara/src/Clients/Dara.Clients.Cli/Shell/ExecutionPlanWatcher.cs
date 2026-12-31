using System.Text.Json;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Contracts.Notifications;

namespace Dara.Clients.Cli.Shell;

// the signal of a new plan carries only the id of the run: the plan is read in the background and shown with the
// commands that approve or reject it, if this client is the author; the signal goes to every client that may read the run
public sealed class ExecutionPlanWatcher(DaraClient client, AgentRunPrinter printer, ConsoleOutput output)
{
    public void Handle(DaraClientEvent clientEvent)
    {
        if (clientEvent is HubNotificationReceived { Payload: ExecutionPlanCreatedNotification plan })
            _ = ShowAsync(plan.AgentRunId);
    }

    private async Task ShowAsync(Guid agentRunId)
    {
        try
        {
            var run = await client.Api.AgentRuns.GetAsync(agentRunId);
            if (run is null)
                output.Line($"the plan of agent run {agentRunId} is not visible to this client");
            else
                printer.PrintRun(run, client.ClientId);
        }
        catch (Exception e) when (e is DaraApiException or HttpRequestException or IOException or JsonException
                                      or OperationCanceledException or ObjectDisposedException)
        {
            output.Error($"the plan of agent run {agentRunId} could not be read: {e.Message}");
        }
    }
}
