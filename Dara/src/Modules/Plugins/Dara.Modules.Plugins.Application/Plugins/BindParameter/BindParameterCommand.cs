using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.BindParameter;

public record BindParameterCommand(Guid PluginId, string FunctionName, string ParameterName, Guid VariableId, BindingMode Mode) : ICommand;
