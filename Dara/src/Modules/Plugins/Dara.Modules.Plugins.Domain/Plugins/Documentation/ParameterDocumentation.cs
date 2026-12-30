namespace Dara.Modules.Plugins.Domain.Plugins.Documentation;

// configurable: an installation may set the value; hidden: the model never sees the parameter, the value comes from the
// installation or is the c# default. A parameter without an entry is neither
public record ParameterDocumentation(
    string ParameterName,
    string Description,
    bool IsConfigurable,
    bool IsHidden) : IValueObject;
