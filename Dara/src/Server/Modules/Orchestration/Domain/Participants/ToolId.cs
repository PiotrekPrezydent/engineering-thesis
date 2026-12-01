using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.Participants;

// the InstallationFunctionId from plugins, the same id in every module
public record ToolId(Guid Value) : BaseEntityId(Value);
