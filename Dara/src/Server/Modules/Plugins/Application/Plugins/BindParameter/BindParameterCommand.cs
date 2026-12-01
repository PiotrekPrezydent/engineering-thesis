using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.BindParameter;

public record BindParameterCommand(Guid PluginId, string FunctionName, string ParameterName, Guid VariableId, BindingMode Mode) : ICommand;
