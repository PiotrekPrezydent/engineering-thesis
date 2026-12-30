using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;

internal class AddPluginCommandHandler : ICommandHandler<AddPluginCommand, Guid>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IPluginRepository _plugins;
    private readonly IPluginAssemblyReader _reader;
    private readonly ReleaseFileStorage _files;
    private readonly TimeProvider _timeProvider;

    public AddPluginCommandHandler(IFileStorageServerRepository servers, IPluginRepository plugins, IPluginAssemblyReader reader, ReleaseFileStorage files,
        TimeProvider timeProvider)
    {
        _servers = servers;
        _plugins = plugins;
        _reader = reader;
        _files = files;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> HandleAsync(AddPluginCommand command)
    {
        var server = command.ServerId is { } serverId
            ? await _servers.GetByIdAsync(new FileStorageServerId(serverId))
            : await _servers.GetDefaultAsync();
        var ownerId = new UserId(command.OwnerId);
        var contents = _reader.ReadOrThrow(command.Assembly);

        var ownerPlugins = await _plugins.GetByOwnerOnServerAsync(server.Id, ownerId);
        var plugin = Plugin.Create(server, ownerId, ownerPlugins, command.Name, command.Description, contents,
            _timeProvider.GetUtcNow().UtcDateTime, command.Documentation?.ToDocumentation());

        // the file goes to the server before the release is saved, a failed save queues the removal of the file
        await _files.UploadAsync(plugin, plugin.CurrentRelease, command.Assembly);

        await _plugins.AddAsync(plugin);

        return plugin.Id.Value;
    }
}
