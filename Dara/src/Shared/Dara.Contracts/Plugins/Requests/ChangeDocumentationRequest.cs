namespace Dara.Contracts.Plugins.Requests;

// the whole documentation of the current release; an upload takes the same json in PluginFormFields.Documentation
public record ChangeDocumentationRequest(IReadOnlyList<MethodDocumentationRequest> Methods);
