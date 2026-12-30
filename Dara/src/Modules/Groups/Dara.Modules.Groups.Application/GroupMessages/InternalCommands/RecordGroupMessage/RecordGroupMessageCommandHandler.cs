using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;

internal class RecordGroupMessageCommandHandler : ICommandHandler<RecordGroupMessageCommand>
{
    private readonly IGroupRepository _groups;
    private readonly IGroupMessageRepository _messages;
    private readonly TimeProvider _timeProvider;

    public RecordGroupMessageCommandHandler(IGroupRepository groups, IGroupMessageRepository messages, TimeProvider timeProvider)
    {
        _groups = groups;
        _messages = messages;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RecordGroupMessageCommand command)
    {
        var messageId = new GroupMessageId(command.MessageId);
        if (await _messages.ExistsAsync(messageId))
            return;

        Group group;
        try
        {
            group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        }
        catch (EntityNotFoundException)
        {
            // a deleted group gets no more messages, a retry would not find it either
            return;
        }

        await _messages.AddAsync(group.RecordMessage(messageId, command.Channel, command.Author, command.Content,
            _timeProvider.GetUtcNow().UtcDateTime));
    }
}
