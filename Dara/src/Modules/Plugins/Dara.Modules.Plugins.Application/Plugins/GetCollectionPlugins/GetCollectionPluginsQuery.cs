using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Plugins.GetCollectionPlugins;

public record GetCollectionPluginsQuery(Guid CollectionId) : IQuery<IReadOnlyList<PluginSummaryDto>>;
