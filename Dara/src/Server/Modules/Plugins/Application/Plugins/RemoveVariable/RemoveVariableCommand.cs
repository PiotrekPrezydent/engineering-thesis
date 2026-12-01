using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.RemoveVariable;

public record RemoveVariableCommand(Guid PluginId, Guid VariableId) : ICommand;
