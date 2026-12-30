using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.MarkMemberRevoked;

internal record MarkMemberRevokedCommand(Guid MemberId, Guid SuccessorId) : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
