namespace Dara.Contracts.Plugins.Requests;

// the consent to an update: the release the client is to have from now on
public record ChangeInstallationTargetRequest(Guid TargetReleaseId);
