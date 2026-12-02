using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations;

// a json value the user set for one variable on this client
public record VariableValue(PluginVariableId VariableId, string ValueJson) : IValueObject;
