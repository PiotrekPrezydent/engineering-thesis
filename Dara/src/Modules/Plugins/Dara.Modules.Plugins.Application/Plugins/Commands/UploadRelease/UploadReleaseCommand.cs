using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.UploadRelease;

// without documentation the release gets a copy of the previous one; returns the id of the new current release
public record UploadReleaseCommand(Guid PluginId, byte[] Assembly, IReadOnlyList<MethodDocumentationInput>? Documentation) : ICommand<Guid>;
