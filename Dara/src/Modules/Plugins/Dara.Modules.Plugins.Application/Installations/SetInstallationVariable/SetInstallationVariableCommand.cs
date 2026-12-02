using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.SetInstallationVariable;

public record SetInstallationVariableCommand(Guid InstallationId, Guid VariableId, string ValueJson) : ICommand;
