using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Installations.GetAvailablePlugins;

public record GetAvailablePluginsQuery(Guid ClientId) : IQuery<IReadOnlyList<AvailablePluginDto>>;
