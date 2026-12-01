using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Collections.SubscribeCollection;

public record SubscribeCollectionCommand(Guid UserId, Guid CollectionId) : ICommand;
