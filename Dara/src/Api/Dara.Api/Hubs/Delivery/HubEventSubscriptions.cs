using Dara.Api.Modules.Authorization.Notifications;
using Dara.Api.Modules.Groups.Notifications;
using Dara.Api.Modules.Identity.Notifications;
using Dara.Api.Modules.Plugins.Notifications;
using Dara.BuildingBlocks.Application.Messaging;

namespace Dara.Api.Hubs.Delivery;

// every hub handler of Modules/*/Notifications/ in one place, subscribed while the host is built, so before the
// outbox workers of the modules start; leaving one handler out is one line
public static class HubEventSubscriptions
{
    public static void Subscribe(IEventBus eventBus, HubDeliveryQueue queue)
    {
        eventBus.Subscribe(new ClientRegisteredHubHandler(queue));
        eventBus.Subscribe(new ClientRenamedHubHandler(queue));
        eventBus.Subscribe(new ClientRevokedHubHandler(queue));
        eventBus.Subscribe(new RelationsChangedHubHandler(queue));
        eventBus.Subscribe(new GroupCreatedHubHandler(queue));
        eventBus.Subscribe(new MemberJoinedGroupHubHandler(queue));
        eventBus.Subscribe(new MemberLeftGroupHubHandler(queue));
        eventBus.Subscribe(new MemberRemovedFromGroupHubHandler(queue));
        eventBus.Subscribe(new GroupDeletedHubHandler(queue));
        eventBus.Subscribe(new GroupDetailsChangedHubHandler(queue));
        eventBus.Subscribe(new GroupAgentChangedHubHandler(queue));
        eventBus.Subscribe(new GroupMessageSentHubHandler(queue));
        eventBus.Subscribe(new AgentRunStartedHubHandler(queue));
        eventBus.Subscribe(new ExecutionPlanCreatedHubHandler(queue));
        eventBus.Subscribe(new ExecutionPlanGenerationFailedHubHandler(queue));
        eventBus.Subscribe(new AgentRunStatusChangedHubHandler(queue));
        eventBus.Subscribe(new ToolCallAssignedHubHandler(queue));
        eventBus.Subscribe(new ToolCallWithdrawnHubHandler(queue));
        eventBus.Subscribe(new PlanStepStatusChangedHubHandler(queue));
        eventBus.Subscribe(new AgentRunEndedHubHandler(queue));
        eventBus.Subscribe(new ClientPluginsChangedHubHandler(queue));
        eventBus.Subscribe(new StorageServerScanEndedHubHandler(queue));
    }
}
