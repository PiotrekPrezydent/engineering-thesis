using System.Text.Json;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Cli.Common.CLI;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Cli;

// commands and queries of the client over http (the client token of the session); the console passes only text, so
// commands with ids parse them. Groups, agent settings and the configuration of plugins are managed in the account
// panel, not here
public class ApiCommands
{
    private readonly DaraClient _client;
    private readonly DaraApiClient _api;

    public ApiCommands(DaraClient client)
    {
        _client = client;
        _api = client.Api;
    }

    // a message with spaces in double quotes, in the chat of the group
    [CLICommand("sm")]
    public async Task SendGroupMessage(string groupId, string message)
    {
        await CallAsync(() => _api.SendGroupMessageAsync(Guid.Parse(groupId), message, MessageChannels.Chat));
    }

    // a prompt for the agent of the group, e.g. prompt <groupId> "take a photo"
    [CLICommand("prompt")]
    public async Task SendPrompt(string groupId, string prompt)
    {
        await CallAsync(() => _api.SendGroupMessageAsync(Guid.Parse(groupId), prompt, MessageChannels.Agent));
    }

    [CLICommand("mp")]
    public async Task ShowMyPlugins()
    {
        await CallAsync(async () =>
        {
            _client.SyncPlugins();
            await _client.WhenPluginsSyncedAsync();
            ConsoleEvents.PrintPlugins(_client.Plugins, await _api.GetManifestAsync());
        });
    }

    [CLICommand("ar")]
    public async Task ShowAgentRun(string agentRunId)
    {
        await CallAsync(async () =>
        {
            var agentRun = await _api.GetAgentRunAsync(Guid.Parse(agentRunId));
            if (agentRun is null)
            {
                Console.WriteLine("no agent run: only the author and the participants see it");
                return;
            }

            Console.WriteLine($"agent run {agentRun.AgentRunId} in group {agentRun.GroupId}: {agentRun.Status} {agentRun.FailureReason}");
            ConsoleEvents.PrintRun(agentRun);
        });
    }

    [CLICommand("ap")]
    public async Task ApproveExecutionPlan(string agentRunId)
    {
        await CallAsync(() => _api.ApproveExecutionPlanAsync(Guid.Parse(agentRunId)));
    }

    [CLICommand("rj")]
    public async Task RejectExecutionPlan(string agentRunId)
    {
        await CallAsync(() => _api.RejectExecutionPlanAsync(Guid.Parse(agentRunId)));
    }

    [CLICommand("cr")]
    public async Task CancelAgentRun(string agentRunId)
    {
        await CallAsync(() => _api.CancelAgentRunAsync(Guid.Parse(agentRunId)));
    }

    // a refused request shows its problem details, the console waits for the next command
    private async Task CallAsync(Func<Task> call)
    {
        if (!_client.IsSignedIn)
        {
            Console.WriteLine("Sign in first: login <code> (the code comes from the account panel)");
            return;
        }

        try
        {
            await call();
        }
        catch (Exception e) when (e is DaraApiException or HttpRequestException or FormatException or IOException or JsonException)
        {
            Console.WriteLine($"error: {e.Message}");
        }
    }
}
