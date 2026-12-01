namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;

public record InstalledFunctionDto(Guid Id, string Name, bool IsEnabled, string Description);
