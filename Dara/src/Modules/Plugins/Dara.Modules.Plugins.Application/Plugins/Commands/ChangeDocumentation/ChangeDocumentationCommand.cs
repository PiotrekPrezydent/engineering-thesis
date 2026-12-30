using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;

// the whole documentation of the current release, a method that is not here loses its description
public record ChangeDocumentationCommand(Guid PluginId, IReadOnlyList<MethodDocumentationInput> Methods) : ICommand;
