namespace Dara.Contracts.Plugins.Requests;

// null leaves the field as it is
public record ChangePluginRequest(string? Name, string? Description);
