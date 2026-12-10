namespace Dara.Contracts.Plugins.Requests;

// IsConfigurable lets an installation set the value; the model never sees a hidden parameter, its value comes from the
// installation or from the default in the code
public record ParameterDocumentationRequest(
    string ParameterName,
    string Description,
    bool IsConfigurable,
    bool IsHidden);
