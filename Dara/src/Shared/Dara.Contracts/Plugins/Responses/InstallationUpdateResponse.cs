namespace Dara.Contracts.Plugins.Responses;

// what waits for a consent: the current release of the plugin with its current documentation; the release is the target one
// when only the documentation changed
public record InstallationUpdateResponse(Guid ReleaseId, Guid DocumentationId, IReadOnlyList<MethodResponse> Methods);
