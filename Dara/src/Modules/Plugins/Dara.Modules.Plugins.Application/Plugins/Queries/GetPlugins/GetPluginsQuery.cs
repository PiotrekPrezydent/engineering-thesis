using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;

// the host gives the ids of the plugins the caller may see; with InstallableForClientId they are the ones the client may
// install, each with IsInstalled, and none when the client cannot have plugins
public record GetPluginsQuery(IReadOnlyCollection<Guid> Ids, Guid? ServerId, Guid? InstallableForClientId) : IQuery<List<PluginSummaryDto>>;
