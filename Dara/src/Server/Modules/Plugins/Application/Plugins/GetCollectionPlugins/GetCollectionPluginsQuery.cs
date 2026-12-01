using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetCollectionPlugins;

public record GetCollectionPluginsQuery(Guid CollectionId) : IQuery<IReadOnlyList<PluginSummaryDto>>;
