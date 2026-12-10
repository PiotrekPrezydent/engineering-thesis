using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.UploadRelease;

// without documentation the release gets a copy of the previous one; returns the id of the new current release
public record UploadReleaseCommand(Guid PluginId, byte[] Assembly, IReadOnlyList<MethodDocumentation>? Documentation) : ICommand<Guid>;
