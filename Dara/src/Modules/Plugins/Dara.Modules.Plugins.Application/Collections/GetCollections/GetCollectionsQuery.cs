using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Collections.GetCollections;

public record GetCollectionsQuery(Guid UserId) : IQuery<IReadOnlyList<CollectionDto>>;
