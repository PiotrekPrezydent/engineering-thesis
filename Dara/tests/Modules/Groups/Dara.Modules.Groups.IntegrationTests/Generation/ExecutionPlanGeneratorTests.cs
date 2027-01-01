using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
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
        return (GeneratorOn(model), model);
    }

    // the time limit runs on the clock of the test, so a slow computer does not end a plan
    private static ExecutionPlanGenerator GeneratorOn(ScriptedChatClientProvider model, ILogger<ExecutionPlanGenerator>? log = null,
        TimeProvider? clock = null)
    {
        return new ExecutionPlanGenerator([model], new ExecutionPlanGeneratorOptions(TimeoutSeconds: 5), clock ?? new FakeTimeProvider(),
            log ?? NullLogger<ExecutionPlanGenerator>.Instance);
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
                (SaveFileAlias, """{"path":"/battery.txt","content":"level {{result:1}}"}""")),
            Text("The plan is ready."));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        Assert.Equal([GetLevel.ToolId, Notify.ToolId, SaveFile.ToolId], generated.Calls.Select(c => c.ToolId));
        var message = Assert.IsType<TemplateSource>(generated.Calls[1].Arguments.Single().Source);
        Assert.Equal("battery {{result:1}}%", message.Text);
        Assert.Equal([1], message.Numbers);
        Assert.Equal(new LiteralSource("\"/battery.txt\""), generated.Calls[2].Arguments[0].Source);
        Assert.Single(model.CreatedClients);
    }

    // the level is an integer, the content of a file is a text
    [Fact]
    public async Task ResultThatDoesNotFitTheArgumentIsRefused()
    {
        var (generator, _) = Create(
            Calls((GetLevelAlias, "{}")),
            Calls((SaveFileAlias, """{"path":"/battery.txt","content":"{{result:1}}"}""")),
            Text("The plan is ready."));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Contains("content", failed.Reason);
    }

    [Fact]
    public async Task ModelSeesToolsUnderAliasesWithSchemasAndTheDevicesInThePrompt()
    {
        var (generator, model) = Create(Calls((GetLevelAlias, "{}")), Text("done"));

        await GenerateAsync(generator);

        var request = model.Client.Requests[0];
        var tools = request.Tools.Cast<AIFunctionDeclaration>().ToDictionary(t => t.Name);
        Assert.Equal([NotifyAlias, GetLevelAlias, SaveFileAlias], tools.Keys.Order(StringComparer.Ordinal));
        var saveFile = tools[SaveFileAlias];
        Assert.Contains("FileTools.SaveFile description", saveFile.Description);
        Assert.Contains("Bob's phone", saveFile.Description);
        AssertJson("""
            {
              "type": "object",
              "properties": {
                "path": { "type": "string", "pattern": "/.*", "description": "path description" },
                "content": { "type": "string", "description": "content description" }
              },
              "required": ["path", "content"]
            }
            """, saveFile.JsonSchema);
        AssertJson("""{ "type": "boolean" }""", saveFile.ReturnJsonSchema!.Value);

        // each device stands in one line with its tools
        var system = request.Messages[0].Text;
        Assert.Contains("Home", system);
        var phone = Assert.Single(system.Split('\n'), line => line.Contains("Bob's phone"));
        Assert.Contains(SaveFileAlias, phone);
        Assert.Contains(GetLevelAlias, phone);
        Assert.Contains(NotifyAlias, Assert.Single(system.Split('\n'), line => line.Contains("Alice laptop")));
        Assert.Contains("Bob's phone", request.Messages[1].Text);
        Assert.Contains("save my battery level", request.Messages[1].Text);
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

    // an adapter turns arguments it cannot read into a call without any, which a tool with optional parameters would accept
    // one wrong call refuses the whole response, so the model sends both again and the plan has each of them once
    [Fact]
    public async Task GoodCallNextToARefusedOneIsNotInThePlanTwice()
    {
        var (generator, _) = Create(
            Calls((GetLevelAlias, "{}"), (SaveFileAlias, """{"path":"a.txt","content":"x"}""")),
            Calls((GetLevelAlias, "{}"), (SaveFileAlias, """{"path":"/a.txt","content":"x"}""")),
            Text("done"));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        Assert.Equal(["Battery.GetLevel", "FileTools.SaveFile"], generated.Calls.Select(c => c.ToolId.MethodKey));
    }

    // every response is paid for, so a model that only calls and never ends is stopped
    [Fact]
    public async Task ModelThatNeverFinishesIsAFailureAfterTheLastAllowedResponse()
    {
        var limit = new ExecutionPlanGeneratorOptions().MaximumIterations;
        var (generator, model) = Create(Enumerable.Repeat(Calls((GetLevelAlias, "{}")), limit + 1).ToArray());

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Equal($"the model did not finish the plan within {limit} responses", failed.Reason);
        Assert.Equal(limit, model.Client.Requests.Count);
        Assert.Equal((limit * RoundInputTokens, limit * RoundOutputTokens), (failed.Usage.InputTokens, failed.Usage.OutputTokens));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallWithArgumentsThatAreNotJsonGoesBackToTheModel(bool withoutIds)
    {
        const string alias = "BobsPhone_Torch_Shine";
        const string cutOff = """{"level":""";
        var torch = GenerationSamples.Tool(PhoneId, "Bob's phone", "Torch.Shine", [Optional("level", new IntegerType(), "1")]);
        var (generator, model) = Create(
            withoutIds ? CallsWithoutIds((alias, cutOff)) : Calls((alias, cutOff)),
            Calls((alias, """{"level":3}""")),
            Text("done"));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator, Request(group: GroupOf([torch]))));

        Assert.Equal("level", Assert.Single(Assert.Single(generated.Calls).Arguments).Name);
        Assert.Equal($"Error: the arguments of {alias} are not a JSON object",
            Assert.Single(model.Client.Requests[1].Messages.SelectMany(m => m.Contents.OfType<FunctionResultContent>())).Result?.ToString());
    }

    [Fact]
    public async Task ToolWithoutParametersNeedsNoReadableArguments()
    {
        var (generator, _) = Create(Calls((GetLevelAlias, "{")), Text("done"));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        Assert.Empty(Assert.Single(generated.Calls).Arguments);
    }

    // the measurement tool reads this line from the log of the server
    [Fact]
    public async Task LogHasTheResponsesOfTheModelAndTheCallsSentBack()
    {
        var model = new ScriptedChatClientProvider(
            Calls((SaveFileAlias, """{"path":"a.txt","content":"x"}"""), (GetLevelAlias, """{"unit":"percent"}""")),
            Calls((SaveFileAlias, """{"path":"/a.txt","content":"x"}""")),
            Text("done"));
        var log = new RecordingLogger<ExecutionPlanGenerator>();
        var request = Request();

        await GenerateAsync(GeneratorOn(model, log), request);

        Assert.Equal($"Planning of run {request.AgentRunId.Value} took 3 response(s) of the model, 2 call(s) sent back",
            Assert.Single(log.Messages));
    }

    [Fact]
    public async Task CallLeftWithAnErrorInTheLastRoundIsAFailure()
    {
        var (generator, _) = Create(Calls((NotifyAlias, """{"message":"hi","level":7}""")), Text("I could not fix it."));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Contains("level must be at most 3", failed.Reason);
        // both rounds reached the model
        Assert.Equal(2 * RoundInputTokens, failed.Usage?.InputTokens);
    }

    // the google adapter names the answer of a call by its id, so without ids every answer gets the name of the last tool
    [Fact]
    public async Task EveryCallWithoutAnIdGetsItsOwnAnswer()
    {
        var (generator, model) = Create(
            CallsWithoutIds((GetLevelAlias, "{}"), (NotifyAlias, """{"message":"hi"}""")),
            CallsWithoutIds((GetLevelAlias, "{}")),
            Text("done"));

        Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        var sent = model.Client.Requests[^1].Messages.SelectMany(m => m.Contents).ToList();
        var tools = sent.OfType<FunctionCallContent>().ToDictionary(c => c.CallId, c => c.Name);
        Assert.Equal([(GetLevelAlias, "{{result:1}}"), (NotifyAlias, "{{result:2}}"), (GetLevelAlias, "{{result:3}}")],
            sent.OfType<FunctionResultContent>().Select(r => (tools[r.CallId], r.Result?.ToString())));
    }

    [Fact]
    public async Task UnknownToolIsAFailure()
    {
        var (generator, _) = Create(Calls(("BobsPhone_Shell_Run", "{}")), Text("done"));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Contains("BobsPhone_Shell_Run", failed.Reason);
    }

    // the call the model can correct must not be refused because of the one it cannot
    [Fact]
    public async Task ResultOfAnUnknownToolIsNotAnotherError()
    {
        var (generator, model) = Create(
            Calls(("BobsPhone_Shell_Run", "{}"), (NotifyAlias, """{"message":"{{result:1}}"}""")),
            Text("done"));

        await GenerateAsync(generator);

        var answers = model.Client.Requests.Last().Messages
            .SelectMany(m => m.Contents.OfType<FunctionResultContent>())
            .Select(r => r.Result?.ToString())
            .ToList();
        Assert.Contains("is not a tool of this run", answers[0]);
        Assert.Contains("because another call", answers[1]);
    }

    // the calls are checked against each other, so a model that sends thousands would also cost the server
    [Fact]
    public async Task PlanLongerThanTheLimitIsAFailure()
    {
        var calls = Enumerable.Repeat((GetLevelAlias, "{}"), ExecutionPlan.MaxSteps).ToArray();
        var (generator, model) = Create(Calls(calls), Calls((GetLevelAlias, "{}")), Text("done"));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Contains($"more than {ExecutionPlan.MaxSteps} steps", failed.Reason);
        Assert.Equal(2, model.Client.Requests.Count);
        Assert.IsType<PlanGenerated>(await GenerateAsync(Create(Calls(calls), Text("done")).Generator));
    }

    public static TheoryData<string, string> CutAnswers => new()
    {
        { ChatFinishReason.Length.Value, "limit of tokens" },
        { ChatFinishReason.ContentFilter.Value, "filter" }
    };

    [Theory]
    [MemberData(nameof(CutAnswers))]
    public async Task PartOfAnAnswerIsAFailureWithTheReason(string finishReason, string reason)
    {
        var (generator, _) = Create(Text("The files are") with { FinishReason = new ChatFinishReason(finishReason) });

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator));

        Assert.Contains(reason, failed.Reason);
        Assert.Equal((RoundInputTokens, RoundOutputTokens), (failed.Usage.InputTokens, failed.Usage.OutputTokens));
    }

    [Theory]
    [MemberData(nameof(CutAnswers))]
    public async Task PlanLosesOnlyTheAnswerThatWasCut(string finishReason, string _)
    {
        var (generator, _) = Create(Calls((GetLevelAlias, "{}")), Text("The level is") with { FinishReason = new ChatFinishReason(finishReason) });

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        Assert.Single(generated.Calls);
        Assert.Null(generated.AnswerTemplate);
    }

    // the sum of the account goes into a column of 64 bits
    [Fact]
    public async Task TokensAnOwnServerMadeUpDoNotBreakTheUsage()
    {
        var (generator, _) = Create(
            Calls((GetLevelAlias, "{}")) with { Usage = new UsageDetails { InputTokenCount = long.MaxValue, OutputTokenCount = -5 } },
            Calls((GetLevelAlias, "{}")) with { Usage = new UsageDetails { InputTokenCount = long.MaxValue, OutputTokenCount = 7 } },
            Text("done"));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(generator));

        Assert.Equal((200_000_000 + RoundInputTokens, 7 + RoundOutputTokens), (generated.Usage.InputTokens, generated.Usage.OutputTokens));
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
        var model = new ScriptedChatClientProvider(Throws(new InvalidOperationException("bad request for key test-key")));
        var log = new RecordingLogger<ExecutionPlanGenerator>();

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(GeneratorOn(model, log)));

        Assert.Equal("the model provider failed", failed.Reason);
        Assert.Empty(log.Exceptions);
        Assert.DoesNotContain(log.Messages, m => m.Contains("test-key"));
    }

    // a bug behind the answer of the model: the group does not blame the provider and the log says where to look
    [Fact]
    public async Task ErrorOfTheServerIsNotAFailureOfTheProvider()
    {
        var model = new ScriptedChatClientProvider(Nothing());
        var log = new RecordingLogger<ExecutionPlanGenerator>();

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(GeneratorOn(model, log)));

        Assert.Equal("the server failed to plan the run", failed.Reason);
        Assert.Contains(nameof(ExecutionPlanGenerator), Assert.Single(log.Exceptions).StackTrace);
    }

    // the answers that came in time cost the account also when the plan did not come
    [Fact]
    public async Task SlowModelIsAFailureAfterTheTimeLimitWithTheAnswersThatCame()
    {
        var clock = new FakeTimeProvider();
        var model = new ScriptedChatClientProvider(Calls((GetLevelAlias, "{}")), WaitsFor(new TaskCompletionSource().Task, Text("late")));

        var planning = GenerateAsync(GeneratorOn(model, clock: clock));
        await Eventually.WaitUntilAsync(() => model.Client.Requests.Count == 2, "the second question to the model");
        clock.Advance(TimeSpan.FromSeconds(5));

        var failed = Assert.IsType<PlanGenerationFailed>(await planning.WaitAsync(Eventually.Timeout, TestContext.Current.CancellationToken));
        Assert.Contains("5 s", failed.Reason);
        Assert.Equal((RoundInputTokens, RoundOutputTokens), (failed.Usage.InputTokens, failed.Usage.OutputTokens));
    }

    [Theory]
    [InlineData("", "google", "gemini", "api key")]
    [InlineData("key", "openai", "gpt", "openai")]
    [InlineData("key", "google", " ", "model name")]
    public async Task MissingSettingsFailWithoutCallingTheModel(string apiKey, string provider, string modelName, string setting)
    {
        var (generator, model) = Create(Calls((GetLevelAlias, "{}")));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator, Request(apiKey, provider, modelName)));

        Assert.Contains(setting, failed.Reason);
        Assert.Empty(model.CreatedClients);
    }

    // the tools are frozen in the run, so an exception here would only repeat with every retry of the command
    [Fact]
    public async Task ToolThatCannotBeDescribedIsAFailureThatNamesIt()
    {
        var broken = Tool(PhoneId, "Bob's phone", "Lamp.Dim", [Optional("level", new IntegerType(), "not json")]);
        var (generator, model) = Create(Calls((GetLevelAlias, "{}")));

        var failed = Assert.IsType<PlanGenerationFailed>(await GenerateAsync(generator, Request(group: GroupOf([GetLevel, broken]))));

        Assert.Equal("the tool Lamp.Dim of Bob's phone cannot be described to the model", failed.Reason);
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

    // the order of keywords means nothing to a model
    private static void AssertJson(string expected, JsonElement actual)
    {
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual.GetRawText())), actual.GetRawText());
    }
}
