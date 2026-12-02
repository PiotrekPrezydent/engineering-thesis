using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Messages.SendGroupMessage;

public record SendGroupMessageCommand(Guid GroupId, Guid AuthorId, string Content) : ICommand;