using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.DescribeFunction;

public record DescribeFunctionCommand(Guid PluginId, string FunctionName, string Description) : ICommand;
