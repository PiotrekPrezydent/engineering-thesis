using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;

namespace Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;

// internal, a trace of an event; the message id is the id of the event, so a retry finds the message it made
internal record RecordGroupMessageCommand(Guid MessageId, Guid GroupId, MessageChannel Channel, MessageAuthor Author, MessageContent Content)
    : ICommand;
