namespace Dara.Contracts.Plugins.Requests;

// the consent to an update: the release the client is to have from now on and the documentation of it (what the model reads)
public record ChangeInstallationTargetRequest(Guid TargetReleaseId, Guid TargetDocumentationId);
