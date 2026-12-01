using System.Net;
using System.Text.Json;
using Dara.Clients.Core.Api;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.Orchestration;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Server.SystemTests.ClientServer.PromptPlanTests;

namespace Dara.Server.SystemTests.ClientServer;

// an approved plan runs on the devices of bob: every step goes over the hub to its client, which answers at once with an
// ack, and its result comes back over http by the step id; the author follows the steps and the end of the run
public class PlanStepTests
{
    private const string ListArguments = """{"folder":"docs","pattern":"*.txt"}""";
    private const string SaveArguments = """{"name":"files.txt","content":"{{result:1}}"}""";

    [Fact]
    public async Task StepsGoToTheirClientsAndTheirResultsComeBackOverHttp()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Calls((PhoneCreateTextFile, SaveArguments)), Text("Listed and saved."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt save the text files of my laptop in a file on my phone", cancellationToken);

        var list = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "first step at the laptop");
        var listFiles = (await laptop.Api.GetCurrentClientPluginsAsync(cancellationToken)).SelectMany(p => p.Functions).Single(f => f.MethodName == "ListFiles");
        Assert.Equal((listFiles.FunctionId, plan.Steps[0].ToolId, "Files.ListFiles"), (list.FunctionId, list.FunctionId, list.FunctionName));
        Assert.Equal(("docs", "*.txt"), (list.Arguments["folder"].GetString(), list.Arguments["pattern"].GetString()));
        await StepReachedAsync(phone, list.StepId, "Running");
        await laptop.Api.SubmitStepResultAsync(list.StepId, Succeeded("\"notes.txt, plan.docx\""), cancellationToken);

        var save = await phone.WaitForStepAsync(s => s.StepId == plan.Steps[1].StepId, "second step at the phone");
        Assert.Equal("Files.CreateTextFile", save.FunctionName);
        Assert.Equal(("files.txt", "notes.txt, plan.docx"), (save.Arguments["name"].GetString(), save.Arguments["content"].GetString()));
        await StepReachedAsync(phone, save.StepId, "Running");
        await phone.Api.SubmitStepResultAsync(save.StepId, Succeeded("\"created files.txt\""), cancellationToken);

        var ended = await EndOfRunAsync(phone, plan.AgentRunId);
        Assert.Equal(("Completed", null), (ended.Status, ended.FailureReason));
        var run = (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!;
        Assert.Equal("Completed", run.Status);
        Assert.NotNull(run.EndedAt);
        Assert.Equal(["Completed", "Completed"], run.Steps.Select(s => s.Status));
        Assert.Equal(["\"notes.txt, plan.docx\"", "\"created files.txt\""], run.Steps.Select(s => s.ResultJson));
        Assert.Equal("""{"name":"files.txt","content":"notes.txt, plan.docx"}""", run.Steps[1].SentArgumentsJson);
        Assert.Equal(["Sent", "Running", "Completed"], StatusesOf(phone, list.StepId));
        Assert.Equal(["Sent", "Running", "Completed"], StatusesOf(phone, save.StepId));
        Assert.Equal([list.StepId], laptop.Steps.Select(s => s.StepId));
        Assert.Empty(laptop.Events.Received<PlanStepStatusChangedNotification>());
        Assert.Empty(laptop.Events.Received<AgentRunEndedNotification>());
    }

    [Fact]
    public async Task AStepTheClientRejectsFailsTheRun()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        laptop.StepResponder = request => Task.FromResult(new ExecuteStepAck(request.StepId, false, "plugins are not loaded yet"));
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Calls((PhoneCreateTextFile, SaveArguments)), Text("Listed and saved."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt save the text files of my laptop in a file on my phone", cancellationToken);

        var ended = await EndOfRunAsync(phone, plan.AgentRunId);
        Assert.Equal(("Failed", "step 1 (Files.ListFiles) Failed: the client rejected the step: plugins are not loaded yet"),
            (ended.Status, ended.FailureReason));
        var run = (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!;
        Assert.Equal(["Failed", "Cancelled"], run.Steps.Select(s => s.Status));
        Assert.Single(laptop.Steps);
        Assert.Empty(phone.Steps);
    }

    [Fact]
    public async Task AnErrorOfTheFunctionFailsTheRun()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt list the text files of my laptop", cancellationToken);
        var list = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "step at the laptop");
        await StepReachedAsync(phone, list.StepId, "Running");
        await laptop.Api.SubmitStepResultAsync(list.StepId, new StepResultRequest(false, null, "the folder docs does not exist"), cancellationToken);

        var ended = await EndOfRunAsync(phone, plan.AgentRunId);
        Assert.Equal(("Failed", "step 1 (Files.ListFiles) Failed: the folder docs does not exist"), (ended.Status, ended.FailureReason));
        Assert.Equal("Failed", (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!.Steps[0].Status);
    }

    [Fact]
    public async Task NoAckInTimeTimesTheStepOut()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, stepAckTimeout: TimeSpan.FromSeconds(1));
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        var lateAck = new TaskCompletionSource();
        laptop.StepResponder = async request =>
        {
            await lateAck.Task;
            return new ExecuteStepAck(request.StepId, true, null);
        };
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));

        try
        {
            var plan = await ApprovedPlanAsync(phone, groupId, "/prompt list the text files of my laptop", cancellationToken);

            var ended = await EndOfRunAsync(phone, plan.AgentRunId);
            Assert.Equal(("Failed", "step 1 (Files.ListFiles) TimedOut: the client did not accept the step in time or disconnected"),
                (ended.Status, ended.FailureReason));
            Assert.Equal("TimedOut", (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!.Steps[0].Status);
            Assert.Single(laptop.Steps);
        }
        finally
        {
            // the handler of the laptop answers only now, the server stopped waiting long ago
            lateAck.TrySetResult();
        }
    }

    [Fact]
    public async Task ADisconnectWhileTheStepRunsTimesItOut()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt list the text files of my laptop", cancellationToken);
        var list = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "step at the laptop");
        await StepReachedAsync(phone, list.StepId, "Running");

        await laptop.Connection.StopAsync(cancellationToken);

        var ended = await EndOfRunAsync(phone, plan.AgentRunId);
        Assert.Equal("Failed", ended.Status);
        Assert.Equal("TimedOut", (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!.Steps[0].Status);
        var late = await Assert.ThrowsAsync<DaraApiException>(() =>
            laptop.Api.SubmitStepResultAsync(list.StepId, Succeeded("\"too late\""), cancellationToken));
        Assert.Equal((HttpStatusCode.Conflict, "conflict", "PlanStepMustBeWaitingForResultRule"), (late.StatusCode, late.Code, late.Rule));
    }

    [Fact]
    public async Task TheAuthorCancelsTheRunAndALateResultIsStillStored()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Calls((PhoneCreateTextFile, SaveArguments)), Text("Listed and saved."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt save the text files of my laptop in a file on my phone", cancellationToken);
        var list = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "first step at the laptop");
        await StepReachedAsync(phone, list.StepId, "Running");

        var notAuthor = await Assert.ThrowsAsync<DaraApiException>(() => laptop.Api.CancelAgentRunAsync(plan.AgentRunId, cancellationToken));
        await phone.Api.CancelAgentRunAsync(plan.AgentRunId, cancellationToken);
        var ended = await EndOfRunAsync(phone, plan.AgentRunId);
        var twice = await Assert.ThrowsAsync<DaraApiException>(() => phone.Api.CancelAgentRunAsync(plan.AgentRunId, cancellationToken));

        await laptop.Api.SubmitStepResultAsync(list.StepId, Succeeded("\"notes.txt\""), cancellationToken);

        await StepReachedAsync(phone, list.StepId, "Completed");
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden", "OnlyAuthorCanDecideAboutPlanRule"), (notAuthor.StatusCode, notAuthor.Code, notAuthor.Rule));
        Assert.Equal(("Cancelled", null), (ended.Status, ended.FailureReason));
        Assert.Equal((HttpStatusCode.Conflict, "conflict", "AgentRunMustBeInStatusRule"), (twice.StatusCode, twice.Code, twice.Rule));
        var run = (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!;
        Assert.Equal("Cancelled", run.Status);
        Assert.Equal(["Completed", "Cancelled"], run.Steps.Select(s => s.Status));
        Assert.Equal("\"notes.txt\"", run.Steps[0].ResultJson);
        Assert.Empty(phone.Steps);
    }

    [Fact]
    public async Task OnlyTheClientOfAStepAnswersItAndOnlyOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt list the text files of my laptop", cancellationToken);
        var list = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "step at the laptop");
        await StepReachedAsync(phone, list.StepId, "Running");

        var noError = await Assert.ThrowsAsync<DaraApiException>(() =>
            laptop.Api.SubmitStepResultAsync(list.StepId, new StepResultRequest(false, null, " "), cancellationToken));
        var longError = await Assert.ThrowsAsync<DaraApiException>(() =>
            laptop.Api.SubmitStepResultAsync(list.StepId, new StepResultRequest(false, null, new string('e', StepResultLimits.MaxErrorLength + 1)), cancellationToken));
        var unknown = await Assert.ThrowsAsync<DaraApiException>(() =>
            laptop.Api.SubmitStepResultAsync(Guid.NewGuid(), Succeeded("\"notes.txt\""), cancellationToken));
        var foreign = await Assert.ThrowsAsync<DaraApiException>(() =>
            phone.Api.SubmitStepResultAsync(list.StepId, Succeeded("\"stolen\""), cancellationToken));
        await laptop.Api.SubmitStepResultAsync(list.StepId, Succeeded("\"notes.txt\""), cancellationToken);
        var second = await Assert.ThrowsAsync<DaraApiException>(() =>
            laptop.Api.SubmitStepResultAsync(list.StepId, new StepResultRequest(false, null, "again"), cancellationToken));

        Assert.Equal((HttpStatusCode.BadRequest, StepResultErrorCodes.InvalidResult), (noError.StatusCode, noError.Code));
        Assert.Equal((HttpStatusCode.BadRequest, StepResultErrorCodes.InvalidResult), (longError.StatusCode, longError.Code));
        Assert.Equal((HttpStatusCode.NotFound, "not_found", null), (unknown.StatusCode, unknown.Code, unknown.Rule));
        Assert.Equal((HttpStatusCode.NotFound, "not_found", null), (foreign.StatusCode, foreign.Code, foreign.Rule));
        Assert.Equal((HttpStatusCode.Conflict, "conflict", "PlanStepMustBeWaitingForResultRule"), (second.StatusCode, second.Code, second.Rule));
        Assert.Equal(("Completed", null), ((await EndOfRunAsync(phone, plan.AgentRunId)).Status, (await EndOfRunAsync(phone, plan.AgentRunId)).FailureReason));
        Assert.Equal("\"notes.txt\"", (await phone.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!.Steps[0].ResultJson);
    }

    // the author sends the prompt and approves the plan the scripted model made
    private static async Task<ExecutionPlanCreatedNotification> ApprovedPlanAsync(HubTestClient author, Guid groupId, string prompt,
        CancellationToken cancellationToken)
    {
        await author.Api.SendGroupMessageAsync(groupId, prompt, cancellationToken);
        var plan = await author.Events.WaitForAsync<ExecutionPlanCreatedNotification>(n => n.GroupId == groupId, "plan at the author");
        await author.Api.ApproveExecutionPlanAsync(plan.AgentRunId, cancellationToken);
        return plan;
    }

    private static Task<PlanStepStatusChangedNotification> StepReachedAsync(HubTestClient author, Guid stepId, string status)
    {
        return author.Events.WaitForAsync<PlanStepStatusChangedNotification>(n => n.StepId == stepId && n.Status == status, $"step {stepId} {status}");
    }

    private static Task<AgentRunEndedNotification> EndOfRunAsync(HubTestClient author, Guid agentRunId)
    {
        return author.Events.WaitForAsync<AgentRunEndedNotification>(n => n.AgentRunId == agentRunId, $"end of agent run {agentRunId}");
    }

    private static IReadOnlyList<string> StatusesOf(HubTestClient author, Guid stepId)
    {
        return author.Events.Received<PlanStepStatusChangedNotification>().Where(n => n.StepId == stepId).Select(n => n.Status).ToList();
    }

    private static StepResultRequest Succeeded(string resultJson)
    {
        using var document = JsonDocument.Parse(resultJson);
        return new StepResultRequest(true, document.RootElement.Clone(), null);
    }
}
