using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Collections.UnsubscribeCollection;

public record UnsubscribeCollectionCommand(Guid UserId, Guid CollectionId) : ICommand;
