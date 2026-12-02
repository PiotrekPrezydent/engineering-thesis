using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.EnableInstallationFunction;

public record EnableInstallationFunctionCommand(Guid InstallationId, string FunctionName) : ICommand;
