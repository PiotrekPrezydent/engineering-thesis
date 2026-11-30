using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// what a person wrote about one parameter and the variable it is bound to, by the parameter name
public record ParameterDocumentation(string ParameterName, string Description, ParameterBinding? Binding) : IValueObject;
