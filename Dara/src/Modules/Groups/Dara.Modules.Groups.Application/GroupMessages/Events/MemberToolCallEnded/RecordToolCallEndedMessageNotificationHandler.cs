using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.GroupMessages.Commands.RecordGroupMessage;
using Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallEnded;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.MemberToolCallEnded;

// well or badly; the executor is the author, the server when the call had no answer in time
public class RecordToolCallEndedMessageNotificationHandler : IDomainEventNotificationHandler<MemberToolCallEndedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordToolCallEndedMessageNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(MemberToolCallEndedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        MessageAuthor author = domainEvent.Status == MemberToolCallStatus.TimedOut ? new ServerAuthor() : new MemberAuthor(domainEvent.MemberId);

        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notification.NotificationId, domainEvent.GroupId.Value,
            MessageChannel.Agent, author, new ToolCallEnded(domainEvent.ToolCallId)));
    }
}
