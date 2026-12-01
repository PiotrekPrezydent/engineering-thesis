using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Application.Files;
using Dara.Server.Modules.Plugins.Application.Releases;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.UploadRelease;

public class UploadReleaseCommandHandler : ICommandHandler<UploadReleaseCommand, Guid>
{
    private readonly IPluginRepository _plugins;
    private readonly IPluginAssemblyReader _reader;
    private readonly IPluginFileStore _fileStore;

    public UploadReleaseCommandHandler(IPluginRepository plugins, IPluginAssemblyReader reader, IPluginFileStore fileStore)
    {
        _plugins = plugins;
        _reader = reader;
        _fileStore = fileStore;
    }

    public async Task<Guid> HandleAsync(UploadReleaseCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        var contents = _reader.ReadOrThrow(command.Assembly);

        await using var stream = new MemoryStream(command.Assembly);
        await _fileStore.SaveAsync(contents.Hash, stream);

        plugin.UploadRelease(contents);

        return plugin.CurrentReleaseId.Value;
    }
}
