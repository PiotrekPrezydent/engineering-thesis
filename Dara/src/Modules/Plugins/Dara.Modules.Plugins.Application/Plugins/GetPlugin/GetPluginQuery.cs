using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Plugins.GetPlugin;

public record GetPluginQuery(Guid PluginId) : IQuery<PluginDetailsDto>;
