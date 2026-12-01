using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Application.Collections.CreateCollection;

public class CreateCollectionCommandHandler : ICommandHandler<CreateCollectionCommand, Guid>
{
    private readonly IPluginCollectionRepository _collections;

    public CreateCollectionCommandHandler(IPluginCollectionRepository collections)
    {
        _collections = collections;
    }

    public async Task<Guid> HandleAsync(CreateCollectionCommand command)
    {
        var collection = PluginCollection.Create(new UserId(command.CreatorId), command.Name, command.Description, command.IsDefault);
        await _collections.AddAsync(collection);

        return collection.Id.Value;
    }
}
