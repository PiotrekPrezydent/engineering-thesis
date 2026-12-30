using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;

// a client registered in identity, its main client too; the member id is the id of the client, kind is a text of identity
internal record CreateMemberCommand(Guid MemberId, Guid UserId, string Kind, string Name) : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
