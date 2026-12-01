using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Application.Files;
using Dara.Server.Modules.Plugins.Application.Releases;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.AddPlugin;

public class AddPluginCommandHandler : ICommandHandler<AddPluginCommand, Guid>
{
    private readonly IPluginCollectionRepository _collections;
    private readonly IPluginRepository _plugins;
    private readonly IPluginAssemblyReader _reader;
    private readonly IPluginFileStore _fileStore;

    public AddPluginCommandHandler(IPluginCollectionRepository collections, IPluginRepository plugins, IPluginAssemblyReader reader, IPluginFileStore fileStore)
    {
        _collections = collections;
        _plugins = plugins;
        _reader = reader;
        _fileStore = fileStore;
    }

    public async Task<Guid> HandleAsync(AddPluginCommand command)
    {
        var collection = await _collections.GetByIdAsync(new PluginCollectionId(command.CollectionId));
        var contents = _reader.ReadOrThrow(command.Assembly);

        // the file is kept by its hash before the release is saved, a file without a release is harmless
        await using var stream = new MemoryStream(command.Assembly);
        await _fileStore.SaveAsync(contents.Hash, stream);

        var plugin = collection.AddPlugin(await _plugins.GetByCollectionAsync(collection.Id), command.Name, contents);
        await _plugins.AddAsync(plugin);

        return plugin.Id.Value;
    }
}
