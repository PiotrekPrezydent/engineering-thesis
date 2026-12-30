using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Application.Plugins.Commands;

internal static class DocumentationInputMapping
{
    public static List<MethodDocumentation> ToDocumentation(this IReadOnlyList<MethodDocumentationInput> methods)
    {
        return methods.Select(m => new MethodDocumentation(m.MethodKey, m.Description,
                m.Parameters.Select(p => new ParameterDocumentation(p.ParameterName, p.Description, p.IsConfigurable, p.IsHidden)).ToList()))
            .ToList();
    }
}
