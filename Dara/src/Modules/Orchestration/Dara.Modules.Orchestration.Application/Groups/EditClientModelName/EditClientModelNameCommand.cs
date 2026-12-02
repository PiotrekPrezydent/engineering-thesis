using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.Groups.EditClientModelName;

public record EditClientModelNameCommand(Guid GroupId, Guid RequesterId, string ClientModelName) : ICommand;
