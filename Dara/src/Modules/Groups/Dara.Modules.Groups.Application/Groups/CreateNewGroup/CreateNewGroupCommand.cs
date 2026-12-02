using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.CreateNewGroup;

public record CreateNewGroupCommand(Guid CreatorId, string GroupName, string JoinCode) : ICommand<Guid>;