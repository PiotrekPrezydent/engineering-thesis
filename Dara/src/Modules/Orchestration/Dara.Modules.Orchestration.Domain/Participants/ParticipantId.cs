using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.Participants;

public record ParticipantId(Guid Value) : BaseEntityId(Value);