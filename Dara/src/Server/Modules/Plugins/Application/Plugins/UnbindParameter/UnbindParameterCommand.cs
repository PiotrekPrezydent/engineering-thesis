using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.UnbindParameter;

public record UnbindParameterCommand(Guid PluginId, string FunctionName, string ParameterName) : ICommand;
