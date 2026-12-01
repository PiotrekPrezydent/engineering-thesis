namespace Dara.Shared.Contracts.Plugins;

// the mode is Fixed or Preset, any case
public record BindParameterRequest(Guid VariableId, string Mode);
