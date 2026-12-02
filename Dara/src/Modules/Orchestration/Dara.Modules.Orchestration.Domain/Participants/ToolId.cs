using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.Participants;

// the InstallationFunctionId from plugins, the same id in every module
public record ToolId(Guid Value) : BaseEntityId(Value);
