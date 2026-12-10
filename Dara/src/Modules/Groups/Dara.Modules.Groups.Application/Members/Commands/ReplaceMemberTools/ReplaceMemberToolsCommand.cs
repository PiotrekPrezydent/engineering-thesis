using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Integration.Tools;

namespace Dara.Modules.Groups.Application.Members.Commands.ReplaceMemberTools;

// the whole state of one installation; the tools stay in the flat published language of plugins, so the queued command is
// plain json; the source sequence is the number of the state in plugins, not a version of a groups aggregate
public record ReplaceMemberToolsCommand(Guid MemberId, Guid InstallationId, long SourceSequence, IReadOnlyList<ToolDto> Tools)
    : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
