namespace Dara.Server.Modules.Orchestration.Domain.Participants;

// what an agent run takes of a participant, its tools come apart
public record ParticipantSnapshot(ParticipantId ParticipantId, string Name);
