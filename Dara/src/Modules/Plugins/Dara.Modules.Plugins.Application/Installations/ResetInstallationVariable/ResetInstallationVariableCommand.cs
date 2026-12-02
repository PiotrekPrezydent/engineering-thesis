using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.ResetInstallationVariable;

public record ResetInstallationVariableCommand(Guid InstallationId, Guid VariableId) : ICommand;
