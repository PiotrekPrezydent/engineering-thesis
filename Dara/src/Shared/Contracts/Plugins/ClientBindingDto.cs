namespace Dara.Shared.Contracts.Plugins;

// fixed and preset bindings, the mode is the name of the enum value
public record ClientBindingDto(string ParameterName, string VariableKey, string Mode);
