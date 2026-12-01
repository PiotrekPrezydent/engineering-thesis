using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.ResetInstallationVariable;

public record ResetInstallationVariableCommand(Guid InstallationId, Guid VariableId) : ICommand;
