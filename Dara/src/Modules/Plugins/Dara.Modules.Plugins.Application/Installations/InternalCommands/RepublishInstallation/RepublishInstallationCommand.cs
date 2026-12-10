using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.InternalCommands.RepublishInstallation;

// queued per installation after its plugin documentation changed
public record RepublishInstallationCommand(Guid ClientId, Guid InstallationId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
