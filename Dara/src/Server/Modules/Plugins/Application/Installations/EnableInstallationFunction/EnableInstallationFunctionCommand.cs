using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;

public record EnableInstallationFunctionCommand(Guid InstallationId, string FunctionName) : ICommand;
