using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Application.Collections.CreateCollection;

public class CreateCollectionCommandHandler : ICommandHandler<CreateCollectionCommand, Guid>
{
    private readonly IPluginCollectionRepository _collections;
    private readonly IFileStorageServerRepository _servers;

    public CreateCollectionCommandHandler(IPluginCollectionRepository collections, IFileStorageServerRepository servers)
    {
        _collections = collections;
        _servers = servers;
    }

    public async Task<Guid> HandleAsync(CreateCollectionCommand command)
    {
        // a new collection stores its releases on the default file storage server
        var server = await _servers.GetDefaultAsync();

        var collection = PluginCollection.Create(new UserId(command.CreatorId), command.Name, command.Description, server, command.IsDefault);
        await _collections.AddAsync(collection);

        return collection.Id.Value;
    }
}
