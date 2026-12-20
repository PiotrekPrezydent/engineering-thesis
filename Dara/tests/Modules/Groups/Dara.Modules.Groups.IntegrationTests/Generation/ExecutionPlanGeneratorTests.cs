using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Modules.Groups.IntegrationTests.Generation.GenerationSamples;

namespace Dara.Modules.Groups.IntegrationTests.Generation;

// the generator on a scripted model, no test calls the api of a model provider
public class ExecutionPlanGeneratorTests
{
    private const string SaveFileAlias = "BobsPhone_FileTools_SaveFile";
    private const string GetLevelAlias = "BobsPhone_Battery_GetLevel";
    private const string NotifyAlias = "AliceLaptop_Notifications_Notify";

    private static (ExecutionPlanGenerator Generator, ScriptedChatClientProvider Model) Create(params ScriptedRound[] rounds)
    {
        var model = new ScriptedChatClientProvider(rounds);
        var generator = new ExecutionPlanGenerator([model], new ExecutionPlanGeneratorOptions(TimeoutSeconds: 5),
            NullLogger<ExecutionPlanGenerator>.Instance);
        return (generator, model);
    }

    private static async Task<PlanGenerationResult> GenerateAsync(ExecutionPlanGenerator generator, PlanGenerationRequest? request = null)
    {
        return await generator.GenerateAsync(request ?? Request(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AcceptedCallsComeInTheOrderOfTheModelWithResultReferences()
    {
        var (generator, model) = Create(
            Calls((GetLevelAlias, "{}")),
            Calls((NotifyAlias, """{"message":"battery {{result:1}}%"}"""),
                (SaveFileAlias, """{"path":"/battery.txt","content":"{{result:1}}"}""")),
            Text("The plan is ready."));

        var result = await GenerateAsync(generator);

        // the level is an integer, so the whole reference does not fit the content text and the model got an error
        var failed = Assert.IsType<PlanGenerationFailed>(result);
        Assert.Contains("content cannot take the result of call 1", failed.Reason);

        var (fixedGenerator, _) = Create(
            Calls((GetLevelAlias, "{}")),
            Calls((NotifyAlias, """{"message":"battery {{result:1}}%"}"""),
                (SaveFileAlias, """{"path":"/battery.txt","content":"level {{result:1}}"}""")),
            Text("The plan is ready."));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(fixedGenerator));

        Assert.Equal([GetLevel.ToolId, Notify.ToolId, SaveFile.ToolId], generated.Calls.Select(c => c.ToolId));
        var message = Assert.IsType<TemplateSource>(generated.Calls[1].Arguments.Single().Source);
        Assert.Equal("battery {{result:1}}%", message.Text);
        Assert.Equal([1], message.Numbers);
        Assert.Equal(new LiteralSource("\"/battery.txt\""), generated.Calls[2].Arguments[0].Source);
        Assert.Single(model.CreatedClients);
    }

    [Fact]
    public async Task ModelSeesToolsUnderAliasesWithSchemasAndTheDevicesInThePrompt()
    {
        var (generator, model) = Create(Calls((GetLevelAlias, "{}")), Text("done"));

        await GenerateAsync(generator);

        var request = model.Client.Requests[0];
        var tools = request.Tools.Cast<AIFunctionDeclaration>().ToDictionary(t => t.Name);
        Assert.Equal([NotifyAlias, GetLevelAlias, SaveFileAlias], tools.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("FileTools.SaveFile description (device: Bob's phone)", tools[SaveFileAlias].Description);
        Assert.Equal(ToolJsonSchema.Build(SaveFile).GetRawText(), tools[SaveFileAlias].JsonSchema.GetRawText());
        Assert.Equal("""{"type":"boolean"}""", tools[SaveFileAlias].ReturnJsonSchema!.Value.GetRawText());

        var system = request.Messages[0].Text;
        Assert.Contains("the group \"Home\"", system);
        Assert.Contains($"- Bob's phone: {SaveFileAlias}, {GetLevelAlias}", system);
        Assert.Contains($"- Alice laptop: {NotifyAlias}", system);
        Assert.Equal("Bob's phone : save my battery level", request.Messages[1].Text);
        Assert.Equal(("test-key", "gemini-test", new Uri("http://localhost:11434")), model.CreatedClients.Single());
    }

    [Fact]
    public async Task ModelFixesARejectedCallAndTheRejectedCallUsesNoNumber()
    {
        var (generator, model) = Create(
            Calls((SaveFileAlias, """{"path":"a.txt","content":"x"}""")),
            Calls((SaveFileAlias, """{"path":"/a.txt","content":"x"}""")),
            Text("done"));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        Assert.Single(generated.Calls);
        var answers = model.Client.Requests.Last().Messages
            .SelectMany(m => m.Contents.OfType<FunctionResultContent>())
            .Select(r => r.Result?.ToString())
            .ToList();
        Assert.Equal(["Error: path must match pattern /.*", "{{result:1}}"], answers);
    }

    [Fact]
    public async Task CallLeftWithAnErrorInTheLastRoundIsAFailure()
    {
        var (generator, _) = Create(Calls((NotifyAlias, """{"message":"hi","level":7}""")), Text("I could not fix it."));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Equal("the model left a call with an error: Error: level must be at most 3", failed.Reason);
        // both rounds reached the model
        Assert.Equal(2 * RoundInputTokens, failed.Usage?.InputTokens);
    }

    [Fact]
    public async Task UnknownToolIsAFailure()
    {
        var (generator, _) = Create(Calls(("BobsPhone_Shell_Run", "{}")), Text("done"));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.StartsWith("the model left a call with an error:", failed.Reason);
        Assert.Contains("BobsPhone_Shell_Run", failed.Reason);
    }

    [Fact]
    public async Task TextAnswerWithoutCallsIsATextAnswerWithItsTokens()
    {
        var (generator, _) = Create(Text("I need to know which file."));

        var answered = Assert.IsType<TextAnswered>(await GenerateAsync(generator));

        Assert.Equal("I need to know which file.", answered.Text);
        Assert.Equal((RoundInputTokens, RoundOutputTokens), (answered.Usage.InputTokens, answered.Usage.OutputTokens));
    }

    [Fact]
    public async Task ProviderExceptionIsAFailureWithoutTheKey()
    {
        var (generator, _) = Create(Throws(new InvalidOperationException("bad request for key test-key")));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Equal("the model provider failed: bad request for key ***", failed.Reason);
    }

    [Fact]
    public async Task SlowModelIsAFailureAfterTheTimeLimit()
    {
        var gate = new TaskCompletionSource();
        var model = new ScriptedChatClientProvider(WaitsFor(gate.Task, Text("late")));
        var generator = new ExecutionPlanGenerator([model], new ExecutionPlanGeneratorOptions(TimeoutSeconds: 1),
            NullLogger<ExecutionPlanGenerator>.Instance);

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Equal("the model did not finish the plan within 1 s", failed.Reason);
    }

    [Theory]
    [InlineData("", "google", "gemini", "the agent configuration has no api key")]
    [InlineData("key", "openai", "gpt", "unknown model provider 'openai'")]
    [InlineData("key", "google", " ", "the agent configuration has no model name")]
    public async Task MissingSettingsFailWithoutCallingTheModel(string apiKey, string provider, string modelName, string reason)
    {
        var (generator, model) = Create(Calls((GetLevelAlias, "{}")));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator, Request(apiKey, provider, modelName)));

        Assert.Equal(reason, failed.Reason);
        Assert.Empty(model.CreatedClients);
    }

    // no device is connected, the agent still answers
    [Fact]
    public async Task RunWithoutToolsGetsATextAnswer()
    {
        var (generator, model) = Create(Text("Nothing can run now."));

        var answered = Assert.IsType<TextAnswered>(await GenerateAsync(generator, Request(group: GroupOf([]))));

        Assert.Equal("Nothing can run now.", answered.Text);
        Assert.Empty(model.Client.Requests.Single().Tools);
    }
}
