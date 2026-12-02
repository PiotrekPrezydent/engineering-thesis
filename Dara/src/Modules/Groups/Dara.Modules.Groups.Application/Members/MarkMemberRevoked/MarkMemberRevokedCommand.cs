using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Members.MarkMemberRevoked;

public record MarkMemberRevokedCommand(Guid MemberId) : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
