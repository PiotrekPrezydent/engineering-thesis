using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Core.Api;
using Dara.Server.SystemTests.Hosting;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.Plugins;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Server.SystemTests.ClientServer;

// a prompt sent as a group message over http, its plan goes only to the author, who approves or rejects it
public class PromptPlanTests
{
    private const string ApiKey = "client-server-test-key-not-real";
    private const string Prompt = "/prompt list the files on my laptop and save the list on my phone";

    // the tool names the model sees for the devices of bob (participant and Class_Method)
    public const string LaptopListFiles = "BobLaptop_Files_ListFiles";
    public const string PhoneCreateTextFile = "BobPhone_Files_CreateTextFile";

    [Fact]
    public async Task PlanGoesOnlyToTheAuthorWhoApprovesIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(
            Calls((LaptopListFiles, "{}")),
            Calls((PhoneCreateTextFile, """{"name":"files.txt","content":"{{result:1}}"}""")),
            Text("The files of the laptop are listed in a file on the phone."));

        await phone.Api.SendGroupMessageAsync(groupId, Prompt);

        var started = await phone.Events.WaitForAsync<AgentRunStartedNotification>(n => n.GroupId == groupId, "agent run started");
        var plan = await phone.Events.WaitForAsync<ExecutionPlanCreatedNotification>(n => n.AgentRunId == started.AgentRunId, "plan at the author");
        var promptMessage = await phone.Events.WaitForAsync<GroupMessageReceivedNotification>(m => m.Message == Prompt, "prompt in the group");
        Assert.Equal(promptMessage.MessageId, started.MessageId);
        Assert.Equal([laptop.ClientId, phone.ClientId], plan.Steps.Select(s => s.ParticipantId));
        Assert.Equal(["Files.ListFiles", "Files.CreateTextFile"], plan.Steps.Select(s => s.FunctionName));
        Assert.Equal([1, 2], plan.Steps.Select(s => s.Number));
        Assert.Equal("""{"name":"files.txt","content":"{{result:1}}"}""", plan.Steps[1].ArgumentsJson);
        Assert.Equal((ApiKey, "gemini-test", (Uri?)null), Assert.Single(host.Model.CreatedClients));

        await AssertNoAgentRunNotificationsAsync(laptop, groupId);
        Assert.Null(await laptop.Api.GetAgentRunAsync(started.AgentRunId));
        var run = await phone.Api.GetAgentRunAsync(started.AgentRunId);
        Assert.Equal("AwaitingApproval", run!.Status);
        Assert.Equal(plan.Steps.Select(s => s.StepId), run.Steps.Select(s => s.StepId));
        Assert.All(run.Steps, s => Assert.Equal("Pending", s.Status));

        var error = await Assert.ThrowsAsync<DaraApiException>(() => laptop.Api.ApproveExecutionPlanAsync(started.AgentRunId, cancellationToken));
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden", "OnlyAuthorCanDecideAboutPlanRule"), (error.StatusCode, error.Code, error.Rule));
        Assert.Contains("Only the author of the prompt can approve", error.Detail);

        await phone.Api.ApproveExecutionPlanAsync(started.AgentRunId, cancellationToken);

        await phone.Events.WaitForAsync<ExecutionPlanApprovedNotification>(n => n.AgentRunId == started.AgentRunId, "plan approved");
        Assert.Equal("Executing", (await phone.Api.GetAgentRunAsync(started.AgentRunId))!.Status);
        await AssertNoAgentRunNotificationsAsync(laptop, groupId);
    }

    [Fact]
    public async Task AuthorRejectsThePlanAndCannotApproveItLater()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, _, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Calls((LaptopListFiles, "{}")), Text("Files listed."));

        await phone.Api.SendGroupMessageAsync(groupId, "/prompt list the files on my laptop");
        var plan = await phone.Events.WaitForAsync<ExecutionPlanCreatedNotification>(n => n.GroupId == groupId, "plan at the author");

        await phone.Api.RejectExecutionPlanAsync(plan.AgentRunId, cancellationToken);

        await phone.Events.WaitForAsync<AgentRunRejectedNotification>(n => n.AgentRunId == plan.AgentRunId, "run rejected");
        var error = await Assert.ThrowsAsync<DaraApiException>(() => phone.Api.ApproveExecutionPlanAsync(plan.AgentRunId, cancellationToken));
        Assert.Equal((HttpStatusCode.Conflict, "conflict", "AgentRunMustBeInStatusRule"), (error.StatusCode, error.Code, error.Rule));
        Assert.Contains("Cannot approve", error.Detail);
        Assert.Equal("Rejected", (await phone.Api.GetAgentRunAsync(plan.AgentRunId))!.Status);
    }

    [Fact]
    public async Task AnswerWithoutCallsIsAFailureForTheAuthor()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var (phone, laptop, groupId) = await CreateClientsAsync(host, cancellationToken);
        host.Model.Script(Text("I cannot do that."));

        await laptop.Api.SendGroupMessageAsync(groupId, "/prompt make me a coffee");

        var failed = await laptop.Events.WaitForAsync<ExecutionPlanGenerationFailedNotification>(n => n.GroupId == groupId, "failure at the author");
        Assert.False(string.IsNullOrWhiteSpace(failed.Reason));
        Assert.Equal("PlanGenerationFailed", (await laptop.Api.GetAgentRunAsync(failed.AgentRunId))!.Status);
        await AssertNoAgentRunNotificationsAsync(phone, groupId);
    }

    // bob has a phone and a laptop with the files plugin switched on (the phone is the group owner), the owner sets the scripted provider
    public static async Task<(HubTestClient Phone, HubTestClient Laptop, Guid GroupId)> CreateClientsAsync(AppHubTestHost host, CancellationToken cancellationToken)
    {
        var phone = await host.ConnectAsync("bob-phone", cancellationToken);
        var laptop = await host.ConnectAsync("bob-laptop", cancellationToken);

        await host.RenameClientAsync(phone, "Bob-Phone");
        await host.RenameClientAsync(laptop, "Bob-Laptop");
        await SwitchOnFilesAsync(host, phone, laptop);
        await host.WaitForParticipantAsync(phone.ClientId, "Bob-Phone", "Files.CreateTextFile");
        await host.WaitForParticipantAsync(laptop.ClientId, "Bob-Laptop", "Files.ListFiles");

        var group = await host.CreateGroupAsync(phone, "bob-devices", laptop);
        var panel = await host.PanelOfAsync(phone);
        await panel.SetModelAsync(group.GroupId, "google", "gemini-test", ApiKey);

        return (phone, laptop, group.GroupId);
    }

    // every account has a collection with the files plugin, installed on its client like the panel and the client do it
    private static async Task SwitchOnFilesAsync(AppHubTestHost host, HubTestClient phone, HubTestClient laptop)
    {
        foreach (var (client, function) in new[] { (phone, "Files.CreateTextFile"), (laptop, "Files.ListFiles") })
        {
            var panel = await host.PanelOfAsync(client);
            var pluginId = await panel.AddPluginAsync(await panel.CreateCollectionAsync("Files"), "Files", ModulesHost.SampleFile("Files"));

            var response = await panel.InstallAsync(client.ClientId, pluginId);
            await AppHubTestHost.EnsureAsync(response, $"install on {client.ClientId}");
            var installationId = (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;

            var wanted = (await client.Api.GetCurrentClientPluginsAsync()).Single(p => p.PluginInstallationId == installationId);
            await AppHubTestHost.EnsureAsync(await client.ConfirmPluginAsync(installationId, wanted.ReleaseId, wanted.ReleaseHash), "confirmation");
            await AppHubTestHost.EnsureAsync(await panel.EnableInstallationAsync(client.ClientId, installationId), "plugin enabled");
            await AppHubTestHost.EnsureAsync(await panel.EnableFunctionAsync(client.ClientId, installationId, function), "function enabled");
        }
    }

    // a message of the client after the plan arrives after every earlier notification for that client
    private static async Task AssertNoAgentRunNotificationsAsync(HubTestClient client, Guid groupId)
    {
        var marker = $"marker-{Guid.NewGuid():N}";
        await client.Api.SendGroupMessageAsync(groupId, marker);
        await client.Events.WaitForAsync<GroupMessageReceivedNotification>(m => m.Message == marker, $"marker at {client.Identifier}");

        Assert.Empty(client.Events.Received<AgentRunStartedNotification>());
        Assert.Empty(client.Events.Received<ExecutionPlanCreatedNotification>());
        Assert.Empty(client.Events.Received<ExecutionPlanGenerationFailedNotification>());
        Assert.Empty(client.Events.Received<ExecutionPlanApprovedNotification>());
        Assert.Empty(client.Events.Received<AgentRunRejectedNotification>());
        Assert.Empty(client.Events.Received<PlanStepStatusChangedNotification>());
        Assert.Empty(client.Events.Received<AgentRunEndedNotification>());
    }
}
