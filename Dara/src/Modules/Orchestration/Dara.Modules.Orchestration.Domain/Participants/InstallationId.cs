using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.Participants;

// the PluginInstallationId from plugins, says which tools one state of an installation replaces
public record InstallationId(Guid Value) : BaseEntityId(Value);
