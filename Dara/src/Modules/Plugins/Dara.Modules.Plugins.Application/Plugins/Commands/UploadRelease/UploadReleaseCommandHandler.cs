using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.UploadRelease;

internal class UploadReleaseCommandHandler : ICommandHandler<UploadReleaseCommand, Guid>
{
    private readonly IPluginRepository _plugins;
    private readonly IFileStorageServerRepository _servers;
    private readonly IPluginAssemblyReader _reader;
    private readonly ReleaseFileStorage _files;
    private readonly TimeProvider _timeProvider;

    public UploadReleaseCommandHandler(IPluginRepository plugins, IFileStorageServerRepository servers, IPluginAssemblyReader reader, ReleaseFileStorage files,
        TimeProvider timeProvider)
    {
        _plugins = plugins;
        _servers = servers;
        _reader = reader;
        _files = files;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> HandleAsync(UploadReleaseCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        var server = await _servers.GetByIdAsync(plugin.ServerId);
        var contents = _reader.ReadOrThrow(command.Assembly);

        plugin.UploadRelease(server, contents, _timeProvider.GetUtcNow().UtcDateTime, command.Documentation?.ToDocumentation());

        // the release is saved after the handler, so a failed upload leaves no release without a file, and a failed save
        // queues the removal of the file
        await _files.UploadAsync(plugin, plugin.CurrentRelease, command.Assembly);

        return plugin.CurrentReleaseId.Value;
    }
}
