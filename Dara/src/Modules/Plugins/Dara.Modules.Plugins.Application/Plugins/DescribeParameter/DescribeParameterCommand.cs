using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.DescribeParameter;

public record DescribeParameterCommand(Guid PluginId, string FunctionName, string ParameterName, string Description) : ICommand;
