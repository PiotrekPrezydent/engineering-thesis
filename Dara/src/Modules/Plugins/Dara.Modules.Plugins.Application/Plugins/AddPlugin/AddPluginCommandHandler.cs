using Dara.Modules.Plugins.Domain.Common;
using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.AddPlugin;

public class AddPluginCommandHandler : ICommandHandler<AddPluginCommand, Guid>
{
    private readonly IPluginCollectionRepository _collections;
    private readonly IPluginRepository _plugins;
    private readonly IPluginAssemblyReader _reader;
    private readonly ReleaseFileStorage _files;

    public AddPluginCommandHandler(IPluginCollectionRepository collections, IPluginRepository plugins, IPluginAssemblyReader reader, ReleaseFileStorage files)
    {
        _collections = collections;
        _plugins = plugins;
        _reader = reader;
        _files = files;
    }

    public async Task<Guid> HandleAsync(AddPluginCommand command)
    {
        var collection = await _collections.GetByIdAsync(new PluginCollectionId(command.CollectionId));
        var contents = _reader.ReadOrThrow(command.Assembly);

        var plugin = collection.AddPlugin(await _plugins.GetByCollectionAsync(collection.Id), command.Name, contents,
            command.CreatorId is { } creator ? new UserId(creator) : null);

        // the file goes to the place the release names before the release is saved, a file without a release is harmless
        await _files.UploadAsync(plugin.CurrentRelease, command.Assembly);
        await _plugins.AddAsync(plugin);

        return plugin.Id.Value;
    }
}
