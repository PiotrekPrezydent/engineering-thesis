using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Integration.Tools;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;

// the whole state of one installation, numbered by plugins; the tools stay in its published language, so the queue holds plain json
internal record ReplaceMemberToolsCommand(Guid MemberId, Guid InstallationId, long SourceSequence, IReadOnlyList<ToolDto> Tools)
    : IOrderedInternalCommand
{
    // queued commands of one member run in order
    [JsonIgnore]
    public string OrderingKey => $"member:{MemberId}";
}
