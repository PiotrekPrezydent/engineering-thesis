using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations;

// a json value the user set for one variable on this client
public record VariableValue(PluginVariableId VariableId, string ValueJson) : IValueObject;
