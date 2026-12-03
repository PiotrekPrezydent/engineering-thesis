using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.UploadRelease;

public class UploadReleaseCommandHandler : ICommandHandler<UploadReleaseCommand, Guid>
{
    private readonly IPluginRepository _plugins;
    private readonly IPluginCollectionRepository _collections;
    private readonly IPluginAssemblyReader _reader;
    private readonly ReleaseFileStorage _files;

    public UploadReleaseCommandHandler(IPluginRepository plugins, IPluginCollectionRepository collections, IPluginAssemblyReader reader, ReleaseFileStorage files)
    {
        _plugins = plugins;
        _collections = collections;
        _reader = reader;
        _files = files;
    }

    public async Task<Guid> HandleAsync(UploadReleaseCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        var collection = await _collections.GetByIdAsync(plugin.CollectionId);
        var contents = _reader.ReadOrThrow(command.Assembly);

        plugin.UploadRelease(collection, contents);

        // the release is saved after the handler, so a failed upload leaves no release without a file
        await _files.UploadAsync(plugin.CurrentRelease, command.Assembly);

        return plugin.CurrentReleaseId.Value;
    }
}
