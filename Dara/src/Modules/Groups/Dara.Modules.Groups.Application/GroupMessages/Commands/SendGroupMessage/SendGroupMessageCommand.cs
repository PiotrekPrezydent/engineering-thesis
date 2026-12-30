using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;

// the author is the client of the request; a text in the agent channel is a prompt and starts a run
public record SendGroupMessageCommand(Guid GroupId, Guid AuthorId, string Channel, string Text) : ICommand<SendGroupMessageResult>;
