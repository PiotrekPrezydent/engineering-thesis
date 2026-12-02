using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.UploadRelease;

// returns the id of the new current release
public record UploadReleaseCommand(Guid PluginId, byte[] Assembly) : ICommand<Guid>;
