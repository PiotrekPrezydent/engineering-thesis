using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.RemoveInstallation;

// queued per installation after its plugin was removed
internal record RemoveInstallationCommand(Guid ClientId, Guid InstallationId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
