using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

// a parameter filled from a plugin variable on the client
public record ParameterBinding(PluginVariableId VariableId, BindingMode Mode) : IValueObject;
