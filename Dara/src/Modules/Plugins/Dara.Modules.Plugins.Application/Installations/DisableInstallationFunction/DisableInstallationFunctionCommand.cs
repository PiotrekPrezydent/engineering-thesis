using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.DisableInstallationFunction;

public record DisableInstallationFunctionCommand(Guid InstallationId, string FunctionName) : ICommand;
