using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.SetInstallationVariable;

public record SetInstallationVariableCommand(Guid InstallationId, Guid VariableId, string ValueJson) : ICommand;
