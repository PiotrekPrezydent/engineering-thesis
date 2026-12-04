using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Orchestration.Domain.Participants.Events;

// the tools of one installation of the participant changed: the new ones join the graph of relations (the client
// executes them, the installation is their parent), the gone ones leave it
public record ParticipantToolsChangedDomainEvent(ParticipantId ParticipantId, InstallationId InstallationId, IReadOnlyList<ToolId> Added,
    IReadOnlyList<ToolId> Removed) : DomainEventBase;
