namespace Dara.Modules.Plugins.Application.Plugins.Commands;

public record ParameterDocumentationInput(string ParameterName, string Description, bool IsConfigurable, bool IsHidden);
