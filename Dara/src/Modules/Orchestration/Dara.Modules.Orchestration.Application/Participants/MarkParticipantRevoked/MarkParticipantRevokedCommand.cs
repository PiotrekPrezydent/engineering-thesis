using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.Participants.MarkParticipantRevoked;

public record MarkParticipantRevokedCommand(Guid ParticipantId) : IOrderedInternalCommand
{
    // queued commands of one participant run in order
    [JsonIgnore]
    public string OrderingKey => $"participant:{ParticipantId}";
}
