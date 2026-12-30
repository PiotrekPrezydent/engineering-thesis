using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;

public record RenameGroupCommand(Guid GroupId, Guid EditorId, string Name) : ICommand;
