using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.RenameMember;

// the name is numbered by identity
internal record RenameMemberCommand(Guid MemberId, long SourceSequence, string Name) : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
