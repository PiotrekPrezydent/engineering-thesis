using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.GroupMessages;

namespace Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;

// the author is the client of the request; a text in the agent channel is a prompt and starts a run
public record SendGroupMessageCommand(Guid GroupId, Guid AuthorId, MessageChannel Channel, string Text) : ICommand<SendGroupMessageResult>;
