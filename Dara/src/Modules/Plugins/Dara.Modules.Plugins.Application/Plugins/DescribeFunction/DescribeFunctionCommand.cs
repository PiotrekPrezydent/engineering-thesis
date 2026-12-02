using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.DescribeFunction;

public record DescribeFunctionCommand(Guid PluginId, string FunctionName, string Description) : ICommand;
