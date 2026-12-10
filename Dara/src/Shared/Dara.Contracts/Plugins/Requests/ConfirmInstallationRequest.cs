namespace Dara.Contracts.Plugins.Requests;

// the client downloaded the release and checked the sha-256 of the file
public record ConfirmInstallationRequest(Guid ReleaseId, string Hash);
