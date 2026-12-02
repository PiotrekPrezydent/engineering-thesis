using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Collections.UnsubscribeCollection;

public record UnsubscribeCollectionCommand(Guid UserId, Guid CollectionId) : ICommand;
