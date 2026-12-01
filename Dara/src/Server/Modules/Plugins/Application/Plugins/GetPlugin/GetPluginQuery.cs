using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record GetPluginQuery(Guid PluginId) : IQuery<PluginDetailsDto>;
