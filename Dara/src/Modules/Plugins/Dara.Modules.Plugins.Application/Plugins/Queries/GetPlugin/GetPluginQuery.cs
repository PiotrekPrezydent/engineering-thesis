using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;

public record GetPluginQuery(Guid PluginId) : IQuery<PluginDetailsDto>;
