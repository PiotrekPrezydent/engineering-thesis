using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;

public record DeleteGroupCommand(Guid GroupId, Guid EditorId) : ICommand;
