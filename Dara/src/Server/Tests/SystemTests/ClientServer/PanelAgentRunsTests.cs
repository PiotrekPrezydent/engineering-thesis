using System.Net.Http.Json;
using Dara.Shared.Contracts.Clients;
using Dara.Shared.Contracts.Groups;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.Orchestration;
using Dara.Shared.Contracts.StateSnapshots;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Server.SystemTests.ClientServer.PromptPlanTests;

namespace Dara.Server.SystemTests.ClientServer;

// agent runs on behalf of the author client: the panel of the account lists and reads the runs one client of the account
// authored and approves, rejects or cancels them for it (the prompt itself goes as a panel group message, on the scripted model)
public class PanelAgentRunsTests
{
    private const string ListArguments = """{"folder":"docs","pattern":"*.txt"}""";

    [Fact]
    public async Task TheListShowsOnlyTheRunsOfThatClientAndOnlyItsAuthorReadsARun()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, _, groupId) = await CreateClientsAsync(host, cancellationToken);
        var spare = await host.ConnectAnotherClientAsync(phone, cancellationToken);
        var panel = await host.PanelOfAsync(phone);
        var spareGroup = await host.CreateGroupAsync(phone, "spare-devices", spare);
        await panel.SetModelAsync(spareGroup.GroupId, "google", "gemini-test", "panel-runs-test-key-not-real");

        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));
        var phonePlan = await PromptAsync(panel, phone, groupId, "/prompt list the text files of my laptop");
        host.Model.Script(Calls((PhoneCreateTextFile, """{"name":"a.txt","content":"x"}""")), Text("Saved."));
        var sparePlan = await PromptAsync(panel, spare, spareGroup.GroupId, "/prompt save a text file on my phone");

        var phoneRuns = await ReadAsync<List<AgentRunSummaryResponse>>(panel, AgentRunRoutes.ClientAgentRuns(phone.ClientId));
        var spareRuns = await ReadAsync<List<AgentRunSummaryResponse>>(panel, AgentRunRoutes.ClientAgentRuns(spare.ClientId));
        var inSpareGroup = await ReadAsync<List<AgentRunSummaryResponse>>(panel, AgentRunRoutes.ClientAgentRunsOfGroup(phone.ClientId, spareGroup.GroupId));
        var inOwnGroup = await ReadAsync<List<AgentRunSummaryResponse>>(panel, AgentRunRoutes.ClientAgentRunsOfGroup(phone.ClientId, groupId));
        var run = await ReadAsync<AgentRunSnapshot>(panel, AgentRunRoutes.ClientAgentRun(phone.ClientId, phonePlan.AgentRunId));
        var notAuthor = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, AgentRunRoutes.ClientAgentRun(phone.ClientId, sparePlan.AgentRunId)));
        var unknown = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, AgentRunRoutes.ClientAgentRun(phone.ClientId, Guid.NewGuid())));

        var mine = Assert.Single(phoneRuns);
        Assert.Equal((phonePlan.AgentRunId, groupId, "list the text files of my laptop", "AwaitingApproval", null, 1),
            (mine.AgentRunId, mine.GroupId, mine.Prompt, mine.Status, mine.FailureReason, mine.StepCount));
        Assert.Null(mine.EndedAt);
        Assert.Equal(sparePlan.AgentRunId, Assert.Single(spareRuns).AgentRunId);
        Assert.Empty(inSpareGroup);
        Assert.Equal(phonePlan.AgentRunId, Assert.Single(inOwnGroup).AgentRunId);
        Assert.Equal((phonePlan.AgentRunId, phone.ClientId, "AwaitingApproval"), (run.AgentRunId, run.AuthorId, run.Status));
        Assert.Equal("Files.ListFiles", Assert.Single(run.Steps).FunctionName);
        Assert.Equal((404, "not_found"), (notAuthor.Status, notAuthor.Code));
        Assert.Equal((404, "not_found"), (unknown.Status, unknown.Code));
    }

    [Fact]
    public async Task ApprovingFromThePanelSendsTheStepsToTheirClients()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        var panel = await host.PanelOfAsync(phone);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));
        var plan = await PromptAsync(panel, phone, groupId, "/prompt list the text files of my laptop");

        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientApprove(phone.ClientId, plan.AgentRunId)), "approve");

        await phone.Events.WaitForAsync<ExecutionPlanApprovedNotification>(n => n.AgentRunId == plan.AgentRunId, "plan approved");
        var step = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "step at the laptop");
        Assert.Equal("Files.ListFiles", step.FunctionName);
        Assert.Equal("Executing", (await ReadAsync<AgentRunSnapshot>(panel, AgentRunRoutes.ClientAgentRun(phone.ClientId, plan.AgentRunId))).Status);
    }

    [Fact]
    public async Task RejectingFromThePanelEndsTheRun()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        var panel = await host.PanelOfAsync(phone);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));
        var plan = await PromptAsync(panel, phone, groupId, "/prompt list the text files of my laptop");

        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientReject(phone.ClientId, plan.AgentRunId)), "reject");

        await phone.Events.WaitForAsync<AgentRunRejectedNotification>(n => n.AgentRunId == plan.AgentRunId, "run rejected");
        var run = await ReadAsync<AgentRunSnapshot>(panel, AgentRunRoutes.ClientAgentRun(phone.ClientId, plan.AgentRunId));
        Assert.Equal("Rejected", run.Status);
        Assert.Empty(laptop.Steps);
        var approve = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientApprove(phone.ClientId, plan.AgentRunId)));
        Assert.Equal((409, "conflict", "AgentRunMustBeInStatusRule"), (approve.Status, approve.Code, approve.Rule));
    }

    [Fact]
    public async Task CancelWorksOnlyWhileTheRunIsExecuting()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        var panel = await host.PanelOfAsync(phone);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));
        var plan = await PromptAsync(panel, phone, groupId, "/prompt list the text files of my laptop");
        var cancelPath = AgentRunRoutes.ClientCancel(phone.ClientId, plan.AgentRunId);

        var early = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, cancelPath));
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientApprove(phone.ClientId, plan.AgentRunId)), "approve");
        var step = await laptop.WaitForStepAsync(s => s.StepId == plan.Steps[0].StepId, "step at the laptop");
        await phone.Events.WaitForAsync<PlanStepStatusChangedNotification>(n => n.StepId == step.StepId && n.Status == "Running", "step running");
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, cancelPath), "cancel");
        await phone.Events.WaitForAsync<AgentRunEndedNotification>(n => n.AgentRunId == plan.AgentRunId, "run ended");
        var late = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, cancelPath));

        Assert.Equal((409, "conflict", "AgentRunMustBeInStatusRule"), (early.Status, early.Code, early.Rule));
        Assert.Equal("Cancelled", (await ReadAsync<AgentRunSnapshot>(panel, AgentRunRoutes.ClientAgentRun(phone.ClientId, plan.AgentRunId))).Status);
        Assert.Equal((409, "conflict", "AgentRunMustBeInStatusRule"), (late.Status, late.Code, late.Rule));
    }

    [Fact]
    public async Task OnlyTheAuthorClientDecidesAndForeignOrRevokedClientsAreRefused()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, _, groupId) = await CreateClientsAsync(host, cancellationToken);
        var stranger = await host.ConnectAsync("par-stranger", cancellationToken);
        var spare = await host.ConnectAnotherClientAsync(phone, cancellationToken);
        var panel = await host.PanelOfAsync(phone);
        host.Model.Script(Calls((LaptopListFiles, ListArguments)), Text("Listed."));
        var plan = await PromptAsync(panel, phone, groupId, "/prompt list the text files of my laptop");

        // another client of the same account is no author, so the run is a 404 for it and a decision is refused
        var asSpare = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, AgentRunRoutes.ClientAgentRun(spare.ClientId, plan.AgentRunId)));
        var approveAsSpare = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientApprove(spare.ClientId, plan.AgentRunId)));
        var foreign = await Problems(panel, stranger.ClientId, plan.AgentRunId);
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, ClientRoutes.Revoke(spare.ClientId)), "revoke");
        var revoked = await Problems(panel, spare.ClientId, plan.AgentRunId);

        Assert.Equal((404, "not_found"), (asSpare.Status, asSpare.Code));
        Assert.Equal((403, "forbidden", "OnlyAuthorCanDecideAboutPlanRule"), (approveAsSpare.Status, approveAsSpare.Code, approveAsSpare.Rule));
        Assert.All(foreign, p => Assert.Equal((404, ClientErrorCodes.ClientNotFound), (p.Status, p.Code)));
        Assert.All(revoked, p => Assert.Equal((409, ClientErrorCodes.ClientRevoked), (p.Status, p.Code)));
        Assert.Equal("AwaitingApproval", (await ReadAsync<AgentRunSnapshot>(panel, AgentRunRoutes.ClientAgentRun(phone.ClientId, plan.AgentRunId))).Status);
    }

    // the prompt goes as a group message of the panel on behalf of the author, its plan comes to the author client
    private static async Task<ExecutionPlanCreatedNotification> PromptAsync(PanelTestClient panel, HubTestClient author, Guid groupId, string prompt)
    {
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, GroupRoutes.MessagesOf(author.ClientId, groupId),
            new SendGroupMessageRequest(prompt)), "prompt");
        return await author.Events.WaitForAsync<ExecutionPlanCreatedNotification>(n => n.GroupId == groupId, $"plan at {author.Identifier}");
    }

    // list, read and the three decisions of a run for one client
    private static async Task<List<(int Status, string? Code)>> Problems(PanelTestClient panel, Guid clientId, Guid agentRunId)
    {
        var responses = new[]
        {
            await panel.SendAsync(HttpMethod.Get, AgentRunRoutes.ClientAgentRuns(clientId)),
            await panel.SendAsync(HttpMethod.Get, AgentRunRoutes.ClientAgentRun(clientId, agentRunId)),
            await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientApprove(clientId, agentRunId)),
            await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientReject(clientId, agentRunId)),
            await panel.SendAsync(HttpMethod.Post, AgentRunRoutes.ClientCancel(clientId, agentRunId))
        };

        var problems = new List<(int Status, string? Code)>();
        foreach (var response in responses)
        {
            var problem = await PanelTestClient.ProblemAsync(response);
            problems.Add((problem.Status, problem.Code));
        }

        return problems;
    }

    private static async Task<T> ReadAsync<T>(PanelTestClient panel, string path)
    {
        var response = await panel.SendAsync(HttpMethod.Get, path);
        await AppHubTestHost.EnsureAsync(response, path);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
