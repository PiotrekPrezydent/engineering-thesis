using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Plugins.Application.Collections.GetCollections;

public record GetCollectionsQuery(Guid UserId) : IQuery<IReadOnlyList<CollectionDto>>;
