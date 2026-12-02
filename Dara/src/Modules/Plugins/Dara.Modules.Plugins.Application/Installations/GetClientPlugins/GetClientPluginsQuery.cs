using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Installations.GetClientPlugins;

// for the client device: every installation of the client with what it must run
public record GetClientPluginsQuery(Guid ClientId) : IQuery<IReadOnlyList<ClientPluginDto>>;
