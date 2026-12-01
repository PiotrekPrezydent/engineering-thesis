using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Groups.Application.Groups.CreateNewGroup;
using Dara.Server.Modules.Groups.Application.Groups.JoinToGroup;
using Dara.Server.Modules.Groups.Application.Messages.SendGroupMessage;
using Dara.Server.Modules.Orchestration.Application.Groups.EditApiKey;
using Dara.Server.Modules.Orchestration.Application.Groups.EditChatClientProviderName;
using Dara.Server.Modules.Orchestration.Application.Groups.EditClientModelName;
using Dara.Server.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantTools;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Integration;
using Dara.Server.Modules.Orchestration.IntegrationTests.Fakes;
using Dara.Server.SystemTests.Hosting;
using Microsoft.EntityFrameworkCore;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Server.SystemTests.Flows;

// a prompt sent to the group in groups becomes a plan in orchestration for the functions installed from plugins
public class PromptToPlanFlowTests
{
    private const string ApiKey = "system-test-key-not-real";

    [Fact]
    public async Task PromptInTheGroupBecomesAPlanForTheClientsOfTheGroup()
    {
        var model = new ScriptedChatClientProvider(
            Calls(("BobLaptop_Files_ListFiles", "{}")),
            Calls(("BobPhone_Files_CreateTextFile", """{"name":"files.txt","content":"{{result:1}}"}""")),
            Text("The files of the laptop are listed in a file on the phone."));
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken, model);
        var plans = new PublishedPlans();
        host.EventBus.Subscribe<AgentRunStartedIntegrationEvent>(plans);
        host.EventBus.Subscribe<ExecutionPlanCreatedIntegrationEvent>(plans);

        var phoneId = await CreateClientAsync(host, "bob-phone", "Bob-Phone", "Files.CreateTextFile");
        var laptopId = await CreateClientAsync(host, "bob-laptop", "Bob-Laptop", "Files.ListFiles");

        var groupId = await host.Groups.ExecuteCommandAsync<CreateNewGroupCommand, Guid>(new CreateNewGroupCommand(phoneId, "bob-devices", "bob-jc"));
        await host.Groups.ExecuteCommandAsync(new JoinToGroupCommand(groupId, laptopId, "bob-jc"));
        await ModulesHost.WaitUntilAsync(async () => await GetSettingsAsync(host, groupId, laptopId) is not null, "laptop in the orchestration group");

        await host.Orchestration.ExecuteCommandAsync(new EditChatClientProviderNameCommand(groupId, phoneId, "google"));
        await host.Orchestration.ExecuteCommandAsync(new EditClientModelNameCommand(groupId, phoneId, "gemini-test"));
        await host.Orchestration.ExecuteCommandAsync(new EditApiKeyCommand(groupId, phoneId, ApiKey));

        await host.Groups.ExecuteCommandAsync(new SendGroupMessageCommand(groupId, laptopId, "hello, nothing to plan"));
        await host.Groups.ExecuteCommandAsync(new SendGroupMessageCommand(groupId, phoneId, "/prompt list the files on my laptop and save the list on my phone"));

        await ModulesHost.WaitUntilAsync(() => Task.FromResult(plans.Created.Count > 0), "plan of the prompt");

        var plan = Assert.Single(plans.Created);
        Assert.Equal(phoneId, plan.AuthorId);
        Assert.Equal(groupId, plan.GroupId);
        Assert.Equal([laptopId, phoneId], plan.Steps.Select(s => s.ParticipantId));
        Assert.Equal(["Files.ListFiles", "Files.CreateTextFile"], plan.Steps.Select(s => s.FunctionName));
        Assert.Equal("""{"name":"files.txt","content":"{{result:1}}"}""", plan.Steps[1].ArgumentsJson);

        Assert.Single(plans.Started);
        Assert.Equal((ApiKey, "gemini-test", (Uri?)null), Assert.Single(model.CreatedClients));
        Assert.Equal("Bob-Phone : list the files on my laptop and save the list on my phone",
            model.Client.Requests[0].Messages.Last().Text);
    }

    // an account with one client of this name, the files plugin installed on it with one function switched on; the id of
    // the client is the member and the participant
    private static async Task<Guid> CreateClientAsync(ModulesHost host, string identifier, string name, string functionName)
    {
        var tokens = await host.CreateClientAsync(identifier, name);
        var clientId = tokens.ClientId;

        await ModulesHost.WaitUntilAsync(() => ModulesHost.ReadAsync(host.OrchestrationRoot,
            model => model.Query<Participant>().AnyAsync(p => p.Id.Match(clientId) && p.Name == name)), "participant of the new client");

        await host.InstallSampleAsync(tokens.UserId, clientId, "Files", functionName);

        await ModulesHost.WaitUntilAsync(async () =>
            (await host.Orchestration.ExecuteQueryAsync<GetParticipantToolsQuery, List<ParticipantToolDto>>(new GetParticipantToolsQuery(clientId)))
            .Any(t => t.Name == functionName), "tools of the participant");

        return clientId;
    }

    private static Task<GroupAgentSettingsDto?> GetSettingsAsync(ModulesHost host, Guid groupId, Guid requesterId)
    {
        return host.Orchestration.ExecuteQueryAsync<GetGroupAgentSettingsQuery, GroupAgentSettingsDto?>(new GetGroupAgentSettingsQuery(groupId, requesterId));
    }

    // the outbox loop of orchestration publishes on its own thread
    private class PublishedPlans :
        IIntegrationEventHandler<AgentRunStartedIntegrationEvent>,
        IIntegrationEventHandler<ExecutionPlanCreatedIntegrationEvent>
    {
        private readonly Lock _lock = new();
        private readonly List<AgentRunStartedIntegrationEvent> _started = new();
        private readonly List<ExecutionPlanCreatedIntegrationEvent> _created = new();

        public IReadOnlyList<AgentRunStartedIntegrationEvent> Started
        {
            get
            {
                lock (_lock)
                    return _started.ToList();
            }
        }

        public IReadOnlyList<ExecutionPlanCreatedIntegrationEvent> Created
        {
            get
            {
                lock (_lock)
                    return _created.ToList();
            }
        }

        public Task HandleAsync(AgentRunStartedIntegrationEvent integrationEvent)
        {
            lock (_lock)
                _started.Add(integrationEvent);

            return Task.CompletedTask;
        }

        public Task HandleAsync(ExecutionPlanCreatedIntegrationEvent integrationEvent)
        {
            lock (_lock)
                _created.Add(integrationEvent);

            return Task.CompletedTask;
        }
    }
}
