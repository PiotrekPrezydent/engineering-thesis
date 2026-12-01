using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.DescribeParameter;

public record DescribeParameterCommand(Guid PluginId, string FunctionName, string ParameterName, string Description) : ICommand;
