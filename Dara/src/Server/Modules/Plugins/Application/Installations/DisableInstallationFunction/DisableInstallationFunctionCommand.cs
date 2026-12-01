using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.DisableInstallationFunction;

public record DisableInstallationFunctionCommand(Guid InstallationId, string FunctionName) : ICommand;
