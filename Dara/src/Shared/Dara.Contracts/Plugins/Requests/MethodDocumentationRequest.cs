namespace Dara.Contracts.Plugins.Requests;

// the description is for the model
public record MethodDocumentationRequest(
    string MethodKey,
    string Description,
    IReadOnlyList<ParameterDocumentationRequest> Parameters);
