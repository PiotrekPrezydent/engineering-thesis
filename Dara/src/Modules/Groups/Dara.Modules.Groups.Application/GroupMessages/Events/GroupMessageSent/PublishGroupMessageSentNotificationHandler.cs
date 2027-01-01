using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Integration.GroupMessages;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.GroupMessageSent;

// the outbox runs after the save, so the run of a prompt exists already; the message does not know it, the run does
internal class PublishGroupMessageSentNotificationHandler : IDomainEventNotificationHandler<GroupMessageSentNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IReadModel _readModel;

    public PublishGroupMessageSentNotificationHandler(IEventBus eventBus, IReadModel readModel)
    {
        _eventBus = eventBus;
        _readModel = readModel;
    }

    public async Task HandleAsync(GroupMessageSentNotification notification)
    {
        var domainEvent = notification.DomainEvent;

        Guid? agentRunId = null;
        if (domainEvent.Channel == MessageChannel.Agent)
        {
            var messageId = domainEvent.MessageId;
            var runId = await _readModel.Query<AgentRun>()
                .Where(r => r.MessageId == messageId)
                .Select(r => r.Id)
                .SingleOrDefaultAsync();
            agentRunId = runId?.Value;
        }

        var memberName = domainEvent.Author is MemberAuthor author ? await NameAsync(author.MemberId, domainEvent.MemberIds) : null;
        var authorDto = MessageAuthorDto.From(domainEvent.Author, memberName);
        var content = MessageContentDto.From(domainEvent.Content);

        await _eventBus.PublishAsync(new GroupMessageSentIntegrationEvent(
            notification.EventIdOf<GroupMessageSentIntegrationEvent>(),
            domainEvent.OccurredOn,
            domainEvent.MessageId.Value,
            domainEvent.GroupId.Value,
            domainEvent.Channel.ToString(),
            new MessageAuthorData(authorDto.Kind, authorDto.MemberId, authorDto.Name),
            new MessageContentData(content.Kind, content.Text, content.MemberId, content.AgentRunId, content.ToolCallId),
            agentRunId,
            domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }

    // as the chat shows it among the members of the group
    private async Task<string> NameAsync(MemberId authorId, IReadOnlyList<MemberId> memberIds)
    {
        var knownIds = memberIds.Append(authorId).Distinct().ToList();
        var members = await _readModel.Query<Member>()
            .Where(m => knownIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name);

        return new MemberNames(members.Select(m => (m.Key, m.Value))).Shown(authorId, members.GetValueOrDefault(authorId) ?? "");
    }
}
