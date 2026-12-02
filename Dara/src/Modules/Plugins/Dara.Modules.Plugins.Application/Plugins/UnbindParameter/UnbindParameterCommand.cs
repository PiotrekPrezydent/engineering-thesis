using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.UnbindParameter;

public record UnbindParameterCommand(Guid PluginId, string FunctionName, string ParameterName) : ICommand;
