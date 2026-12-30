using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.GroupMessages;

namespace Dara.Api.Modules.Groups.Notifications;

// every member gets the message of either channel; the kinds are the texts of the contract
public sealed class GroupMessageSentHubHandler : HubEventHandler<GroupMessageSentIntegrationEvent>
{
    public GroupMessageSentHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(GroupMessageSentIntegrationEvent e)
    {
        var notification = new GroupMessageReceivedNotification(e.MessageId, e.GroupId, e.Channel,
            new MessageAuthorResponse(e.Author.Kind, e.Author.MemberId, e.Author.Name),
            new MessageContentResponse(e.Content.Kind, e.Content.Text, e.Content.MemberId, e.Content.AgentRunId, e.Content.ToolCallId),
            e.AgentRunId);

        yield return new HubNotification(nameof(GroupMessageReceivedNotification), HubGroups.Clients(e.MemberIds),
            client => client.OnGroupMessageReceived(notification));
    }
}
