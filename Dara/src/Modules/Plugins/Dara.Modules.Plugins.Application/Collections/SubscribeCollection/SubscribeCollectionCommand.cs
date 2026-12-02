using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Collections.SubscribeCollection;

public record SubscribeCollectionCommand(Guid UserId, Guid CollectionId) : ICommand;
