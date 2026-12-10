using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;

// the whole documentation of the current release, a method that is not here loses its description
public record ChangeDocumentationCommand(Guid PluginId, IReadOnlyList<MethodDocumentation> Methods) : ICommand;
