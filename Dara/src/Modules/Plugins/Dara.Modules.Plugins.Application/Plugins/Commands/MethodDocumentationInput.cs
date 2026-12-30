using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Application.Plugins.Commands;

// what a person wrote about one method of the uploaded file
public record MethodDocumentationInput(string MethodKey, string Description, IReadOnlyList<ParameterDocumentationInput> Parameters);

public record ParameterDocumentationInput(string ParameterName, string Description, bool IsConfigurable, bool IsHidden);

internal static class DocumentationInputMapping
{
    public static List<MethodDocumentation> ToDocumentation(this IReadOnlyList<MethodDocumentationInput> methods)
    {
        return methods.Select(m => new MethodDocumentation(m.MethodKey, m.Description,
                m.Parameters.Select(p => new ParameterDocumentation(p.ParameterName, p.Description, p.IsConfigurable, p.IsHidden)).ToList()))
            .ToList();
    }
}
