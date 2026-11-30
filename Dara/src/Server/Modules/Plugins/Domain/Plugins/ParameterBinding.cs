using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// a parameter filled from a plugin variable on the client
public record ParameterBinding(PluginVariableId VariableId, BindingMode Mode) : IValueObject;
