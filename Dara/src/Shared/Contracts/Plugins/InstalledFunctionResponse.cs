namespace Dara.Shared.Contracts.Plugins;

public record InstalledFunctionResponse(Guid Id, string Name, bool IsEnabled, string Description);
