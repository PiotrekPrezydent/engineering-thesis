using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Cascades.AutoUpdateInstallation;

// queued per installation with auto update after a release was published
public record AutoUpdateInstallationCommand(Guid ClientId, Guid InstallationId, Guid ReleaseId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
