using System.Text.Json;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using static Dara.Modules.Groups.IntegrationTests.Generation.GenerationSamples;

namespace Dara.Modules.Groups.IntegrationTests.Generation;

// the offline dev model on a fake tool list, no network and no api key
public class DevChatClientProviderTests
{
    private const string Tool = "BobsPhone_Files_ListFiles";

    private static readonly ChatOptions Options = new()
    {
        Tools = [AIFunctionFactory.Create(() => "ok", Tool), AIFunctionFactory.Create(() => "ok", "AliceLaptop_Battery_GetLevel")]
    };

    private static async Task<ChatResponse> AskAsync(string userMessage)
    {
        using var client = new DevChatClientProvider().Create("", "", null);
        return await client.GetResponseAsync(
            [new ChatMessage(ChatRole.System, "system"), new ChatMessage(ChatRole.User, userMessage)], Options, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task APromptWithAToolAndJsonBecomesOneCallWithThoseArguments()
    {
        var response = await AskAsync($$"""Bob : {{Tool}} {"folder":"docs","depth":2}""");

        var call = Assert.IsType<FunctionCallContent>(Assert.Single(response.Messages.Single().Contents));
        Assert.Equal(Tool, call.Name);
        Assert.Equal("docs", ((JsonElement)call.Arguments!["folder"]!).GetString());
        Assert.Equal(2, ((JsonElement)call.Arguments["depth"]!).GetInt32());
        Assert.Equal(ChatFinishReason.ToolCalls, response.FinishReason);
    }

    [Theory]
    [InlineData($"Bob : {Tool}")]
    [InlineData($"Bob : {Tool}   ")]
    [InlineData($"Bob : {Tool} {{}}")]
    public async Task MissingArgumentsMeanAnEmptyObject(string message)
    {
        var response = await AskAsync(message);

        var call = Assert.IsType<FunctionCallContent>(Assert.Single(response.Messages.Single().Contents));
        Assert.Equal(Tool, call.Name);
        Assert.Empty(call.Arguments!);
    }

    [Theory]
    [InlineData("Bob : make me a coffee")]
    [InlineData("Bob : ")]
    [InlineData($"Bob : {Tool} not json")]
    [InlineData($"Bob : {Tool} [1,2]")]
    public async Task AnyOtherPromptGetsATextWithTheFormAndTheToolNames(string message)
    {
        var response = await AskAsync(message);

        Assert.DoesNotContain(response.Messages.SelectMany(m => m.Contents), c => c is FunctionCallContent);
        Assert.Contains("<tool> <json arguments>", response.Text);
        Assert.Contains(Tool, response.Text);
        Assert.Contains("AliceLaptop_Battery_GetLevel", response.Text);
    }

    [Fact]
    public async Task WithoutToolsItSaysThatThereAreNone()
    {
        using var client = new DevChatClientProvider().Create("", "", null);

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Bob : hello")], new ChatOptions(), TestContext.Current.CancellationToken);

        Assert.Contains("no device in the group has a tool now", response.Text);
        Assert.DoesNotContain("Tools:", response.Text);
    }

    [Fact]
    public async Task AfterTheResultOfTheCallItEndsWithAShortText()
    {
        using var client = new DevChatClientProvider().Create("", "", null);
        var call = new FunctionCallContent("c1", Tool, new Dictionary<string, object?>());

        var response = await client.GetResponseAsync(
            [
                new ChatMessage(ChatRole.User, $"Bob : {Tool}"),
                new ChatMessage(ChatRole.Assistant, [call]),
                new ChatMessage(ChatRole.Tool, [new FunctionResultContent("c1", "{result:1}")])
            ],
            Options, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(response.Messages.SelectMany(m => m.Contents), c => c is FunctionCallContent);
        Assert.Equal(DevChatClientProvider.DoneText, response.Text);
    }

    [Fact]
    public async Task TheGeneratorMakesAPlanWithAnEmptyKeyAndModel()
    {
        var generator = new ExecutionPlanGenerator([new DevChatClientProvider()], new ExecutionPlanGeneratorOptions(TimeoutSeconds: 5),
            NullLogger<ExecutionPlanGenerator>.Instance);
        var request = Request(apiKey: "", provider: DevChatClientProvider.Name, model: "") with { PromptText = "BobsPhone_Battery_GetLevel {}" };

        var generated = await generator.GenerateAsync(request, TestContext.Current.CancellationToken);

        Assert.Single(Assert.IsType<PlanGenerated>(generated).Calls);
    }

    [Fact]
    public async Task TheGeneratorAnswersAPromptOfAnotherFormWithTheExpectedForm()
    {
        var generator = new ExecutionPlanGenerator([new DevChatClientProvider()], new ExecutionPlanGeneratorOptions(TimeoutSeconds: 5),
            NullLogger<ExecutionPlanGenerator>.Instance);
        var request = Request(apiKey: "", provider: DevChatClientProvider.Name, model: "") with { PromptText = "make me a coffee" };

        var generated = await generator.GenerateAsync(request, TestContext.Current.CancellationToken);

        var answered = Assert.IsType<TextAnswered>(generated);
        Assert.Contains("<tool> <json arguments>", answered.Text);
        Assert.Contains("BobsPhone_Battery_GetLevel", answered.Text);
    }
}
