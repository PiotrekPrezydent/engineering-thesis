using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationTarget;

// queued after a release was published, per installation on a client of the account that owns the plugin
internal record UpdateInstallationTargetCommand(Guid ClientId, Guid InstallationId, Guid ReleaseId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
