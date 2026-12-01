using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.RemovePlugin;

public record RemovePluginCommand(Guid PluginId) : ICommand;
