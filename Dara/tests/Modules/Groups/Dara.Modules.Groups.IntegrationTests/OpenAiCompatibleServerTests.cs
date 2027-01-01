using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.PlanningScenario;

namespace Dara.Modules.Groups.IntegrationTests;

// the real client of the provider openai against a server of this computer, the way an account uses its own model
public class OpenAiCompatibleServerTests
{
    // Gemini behind such a server signs its calls and refuses the next request when the signature is gone
    private const string Signature = "signature-of-the-thought";

    [Fact]
    public async Task CallOfTheModelGoesBackWithEverythingTheServerPutInIt()
    {
        var answers = new Queue<string>([CallOf(GetFolderAlias), Text("Nothing to save.")]);
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", answers.Dequeue(), "Content-Type: application/json\r\n"));
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            new GroupsHostSettings(ModelTimeoutSeconds: 60, RealProviders: true, AllowedPrivateHost: $"127.0.0.1:{server.Port}"));
        var scenario = await CreateWithServerAsync(host, server);

        var run = await GetRunAsync(host, await scenario.PlanAsync(host));

        Assert.Equal("Photos.GetFolder", Assert.Single(run.Steps).MethodKey);
        Assert.Equal(2, server.Bodies.Count);
        Assert.Contains(Signature, server.Bodies[1]);
    }

    // the address was checked when it was saved, but what it leads to can change later
    [Fact]
    public async Task AddressThatIsNoLongerAllowedIsNotAsked()
    {
        var database = InMemoryDatabase.Create();
        var keys = new ServerKeys(ServerKeys.NewKey(), 1);
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", Text("Hello."), "Content-Type: application/json\r\n"));
        PlanningScenario scenario;
        await using (var allowed = await StartAsync($"127.0.0.1:{server.Port}"))
        {
            scenario = await CreateWithServerAsync(allowed, server);
            await scenario.AnswerAsync(allowed);
        }

        Assert.Single(server.Requests);

        await using var host = await StartAsync(null);
        var run = await RunAsync(host, scenario);

        Assert.Equal(("PlanGenerationFailed", "the model provider cannot be reached"), (run.Status, run.FailureReason));
        Assert.Single(server.Requests);

        Task<GroupsModuleHost> StartAsync(string? allowedHost) => GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            new GroupsHostSettings(ModelTimeoutSeconds: 60, RealProviders: true, AllowedPrivateHost: allowedHost, Database: database, Keys: keys));
    }

    // the library of the provider reads a whole answer into the memory
    [Fact]
    public async Task AnswerThatIsTooBigIsAFailure()
    {
        var answer = Text(new string('a', 9 * 1024 * 1024));
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", answer, "Content-Type: application/json\r\n"));
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            new GroupsHostSettings(ModelTimeoutSeconds: 60, RealProviders: true, AllowedPrivateHost: $"127.0.0.1:{server.Port}"));
        var scenario = await CreateWithServerAsync(host, server);

        var run = await RunAsync(host, scenario);

        Assert.Equal("PlanGenerationFailed", run.Status);
        Assert.StartsWith("the model provider", run.FailureReason);
    }

    // the group of bob asks the model of this server
    private static async Task<PlanningScenario> CreateWithServerAsync(GroupsModuleHost host, LoopbackServer server)
    {
        var scenario = await CreateAsync(host);
        var configurationId = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(new AddAgentConfigurationCommand(scenario.BobId, "own server",
            "openai", "own-model", null, $"http://127.0.0.1:{server.Port}/v1", ""));
        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, configurationId));
        return scenario;
    }

    private static async Task<AgentRunDto> RunAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var runId = await scenario.StartRunAsync(host);
        await host.WaitForEmptyQueuesAsync();
        return await GetRunAsync(host, runId);
    }

    private static string CallOf(string tool) => Completion("tool_calls", $$$"""
        {"role":"assistant","content":null,"tool_calls":[{"id":"call_1","type":"function","function":{"name":"{{{tool}}}","arguments":"{}"},
        "extra_content":{"google":{"thought_signature":"{{{Signature}}}"} } }]}
        """);

    private static string Text(string text) => Completion("stop", $$$"""{"role":"assistant","content":"{{{text}}}"}""");

    private static string Completion(string finishReason, string message) => $$$"""
        {"id":"completion","object":"chat.completion","created":1,"model":"own-model",
        "choices":[{"index":0,"finish_reason":"{{{finishReason}}}","message":{{{message}}} }],
        "usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}
        """;
}
