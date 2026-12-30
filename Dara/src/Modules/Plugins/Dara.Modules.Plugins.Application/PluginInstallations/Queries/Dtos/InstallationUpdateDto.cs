using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

// the current release and documentation of the plugin while the installation targets another one: a new release, or only new
// descriptions and flags of the same release; the consent names both ids, so it covers what was shown and nothing newer
public record InstallationUpdateDto(Guid ReleaseId, Guid DocumentationId, IReadOnlyList<MethodDto> Methods);
