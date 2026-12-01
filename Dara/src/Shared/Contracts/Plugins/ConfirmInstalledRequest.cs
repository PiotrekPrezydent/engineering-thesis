namespace Dara.Shared.Contracts.Plugins;

// the client downloaded the release and checked the hash of the file
public record ConfirmInstalledRequest(Guid ReleaseId, string Hash);
