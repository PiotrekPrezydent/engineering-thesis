using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantTools;

// empty when the participant is not projected yet
public record GetParticipantToolsQuery(Guid ParticipantId) : IQuery<List<ParticipantToolDto>>;

public record ParticipantToolDto(Guid ToolId, Guid InstallationId, string Name, string Description);
