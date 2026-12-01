namespace Dara.Shared.Contracts.Plugins;

// the value already merged, the user or the default of the plugin
public record ClientVariableDto(string Key, string ValueJson);
