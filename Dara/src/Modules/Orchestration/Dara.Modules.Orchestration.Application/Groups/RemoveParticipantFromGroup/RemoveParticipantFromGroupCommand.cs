using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.Groups.RemoveParticipantFromGroup;

public record RemoveParticipantFromGroupCommand(Guid GroupId, Guid ParticipantId) : IOrderedInternalCommand
{
    // queued commands of one group run in order
    [JsonIgnore]
    public string OrderingKey => $"group:{GroupId}";
}