using System.Net;
using System.Net.Sockets;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// the group learns in one of a few sentences why the model did not answer, and never sees what the provider wrote, because a
// provider may repeat the key
public class ProviderFailureTests
{
    private const string RefusedKey = "the model provider refused the api key";
    private const string RefusedLimits = "the model provider refused the request because of its limits";
    private const string Unreachable = "the model provider cannot be reached";
    private const string Other = "the model provider failed";
    private const string MaskedKey = "test************7890";

    public static TheoryData<int?, string> Statuses => new()
    {
        { 401, RefusedKey },
        { 403, RefusedKey },
        { 429, RefusedLimits },
        { 400, Other },
        { 500, Other },
        // no answer at all
        { null, Unreachable }
    };

    [Theory]
    [MemberData(nameof(Statuses))]
    public async Task ReasonFollowsTheStatusAndNeverShowsTheKey(int? status, string reason)
    {
        var failure = new HttpRequestException($"key {PlanningScenario.ApiKey} ({MaskedKey}) is wrong", null, (HttpStatusCode?)status);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Throws(failure));
        var scenario = await PlanningScenario.CreateAsync(host);

        AssertFailed(await RunAsync(host, scenario), reason);
    }

    [Fact]
    public async Task ConnectionThatCannotBeOpenedIsAModelOutOfReach()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Throws(new InvalidOperationException("no answer", new SocketException((int)SocketError.HostNotFound))));
        var scenario = await PlanningScenario.CreateAsync(host);

        AssertFailed(await RunAsync(host, scenario), Unreachable);
    }

    // the real client of a provider against a server of this computer; it is quick, because only a refused key is not tried again
    [Theory]
    [InlineData("401 Unauthorized")]
    [InlineData("403 Forbidden")]
    public async Task AnswerOfARealServerThatRepeatsTheKeyStaysOnTheServer(string status)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer(status,
            $$$"""{"error":{"message":"Incorrect API key provided: {{{PlanningScenario.ApiKey}}} ({{{MaskedKey}}})","code":"invalid_api_key"}}""",
            "Content-Type: application/json\r\n"));
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            new GroupsHostSettings(ModelTimeoutSeconds: 60, RealProviders: true, AllowedPrivateHost: $"127.0.0.1:{server.Port}"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var keyId = await host.ExecuteAsync<AddApiKeyCommand, Guid>(new AddApiKeyCommand(scenario.BobId, "own server", "openai", PlanningScenario.ApiKey));
        var configurationId = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(new AddAgentConfigurationCommand(scenario.BobId, "own server",
            "openai", "own-model", keyId, $"http://127.0.0.1:{server.Port}/v1", ""));
        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, configurationId));

        AssertFailed(await RunAsync(host, scenario), RefusedKey);
        // the server was asked, with the key of the account
        Assert.Contains($"Authorization: Bearer {PlanningScenario.ApiKey}", Assert.Single(server.Requests));
    }

    private static async Task<AgentRunDto> RunAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var runId = await scenario.StartRunAsync(host);
        await host.WaitForEmptyQueuesAsync();
        return await PlanningScenario.GetRunAsync(host, runId);
    }

    private static void AssertFailed(AgentRunDto run, string reason) =>
        Assert.Equal(("PlanGenerationFailed", reason), (run.Status, run.FailureReason));
}
