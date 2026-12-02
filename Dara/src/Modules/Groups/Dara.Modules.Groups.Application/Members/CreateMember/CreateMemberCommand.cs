using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Members.CreateMember;

// a client registered in identity; the member id is the id of the client
public record CreateMemberCommand(
    Guid MemberId,
    Guid UserId,
    string Name) : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
