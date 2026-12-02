using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.RemoveVariable;

public record RemoveVariableCommand(Guid PluginId, Guid VariableId) : ICommand;
