using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Application.Groups.Events.MemberJoinedGroup;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.MemberJoinedGroup;

// the member itself is the author; the id of the message is the id of the notification
internal class RecordMemberJoinedMessageNotificationHandler : IDomainEventNotificationHandler<MemberJoinedGroupNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordMemberJoinedMessageNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(MemberJoinedGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notification.NotificationId, domainEvent.GroupId.Value,
            MessageChannel.Chat, new MemberAuthor(domainEvent.MemberId), new MemberJoined(domainEvent.MemberId), domainEvent.OccurredOn));
    }
}
