using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetAvailablePlugins;

public record GetAvailablePluginsQuery(Guid ClientId) : IQuery<IReadOnlyList<AvailablePluginDto>>;
