namespace Dara.Modules.Plugins.Application.Plugins.Commands;

// what a person wrote about one method of the uploaded file
public record MethodDocumentationInput(string MethodKey, string Description, IReadOnlyList<ParameterDocumentationInput> Parameters);
