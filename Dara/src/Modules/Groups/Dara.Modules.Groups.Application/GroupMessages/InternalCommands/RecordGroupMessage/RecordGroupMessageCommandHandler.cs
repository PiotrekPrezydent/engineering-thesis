using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;

internal class RecordGroupMessageCommandHandler : ICommandHandler<RecordGroupMessageCommand>
{
    private readonly IGroupRepository _groups;
    private readonly IGroupMessageRepository _messages;

    public RecordGroupMessageCommandHandler(IGroupRepository groups, IGroupMessageRepository messages)
    {
        _groups = groups;
        _messages = messages;
    }

    public async Task HandleAsync(RecordGroupMessageCommand command)
    {
        var messageId = new GroupMessageId(command.MessageId);
        if (await _messages.ExistsAsync(messageId))
            return;

        // a deleted group gets no more messages, a retry would not find it either
        var group = await _groups.FindByIdAsync(new GroupId(command.GroupId));
        if (group is null)
            return;

        await _messages.AddAsync(group.RecordMessage(messageId, command.Channel, command.Author, command.Content,
            command.SentAt));
    }
}
