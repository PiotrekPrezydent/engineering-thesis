using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationDocumentation;

// queued after the documentation of a plugin changed, per installation on a client of the account that owns the plugin
internal record UpdateInstallationDocumentationCommand(Guid ClientId, Guid InstallationId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
