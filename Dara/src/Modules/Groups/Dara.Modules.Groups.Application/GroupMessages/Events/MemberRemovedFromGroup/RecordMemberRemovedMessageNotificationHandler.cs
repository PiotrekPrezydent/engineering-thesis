using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Application.Groups.Events.MemberRemovedFromGroup;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.MemberRemovedFromGroup;

// the member did not do it, so the server is the author; the id of the message is the id of the notification
internal class RecordMemberRemovedMessageNotificationHandler : IDomainEventNotificationHandler<MemberRemovedFromGroupNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordMemberRemovedMessageNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(MemberRemovedFromGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notification.NotificationId, domainEvent.GroupId.Value,
            MessageChannel.Chat, new ServerAuthor(), new MemberRemoved(domainEvent.MemberId), domainEvent.OccurredOn));
    }
}
