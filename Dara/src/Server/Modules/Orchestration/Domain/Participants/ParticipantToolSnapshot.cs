using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.Domain.Participants;

// one tool of a participant as an agent run takes it at the start
public record ParticipantToolSnapshot(
    ToolId ToolId,
    ParticipantId ParticipantId,
    InstallationId InstallationId,
    string Name,
    string Description,
    IReadOnlyList<ToolParameter> Parameters,
    TypeDescription? Returns);
