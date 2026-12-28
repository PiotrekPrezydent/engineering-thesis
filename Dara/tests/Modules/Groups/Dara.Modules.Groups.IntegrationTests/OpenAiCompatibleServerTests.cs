using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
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
        var scenario = await CreateAsync(host);
        var configurationId = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(new AddAgentConfigurationCommand(scenario.BobId, "own server",
            "openai", "own-model", null, $"http://127.0.0.1:{server.Port}/v1", ""));
        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, configurationId));

        var run = await GetRunAsync(host, await scenario.PlanAsync(host));

        Assert.Equal("Photos.GetFolder", Assert.Single(run.Steps).MethodKey);
        Assert.Equal(2, server.Bodies.Count);
        Assert.Contains(Signature, server.Bodies[1]);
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
