namespace Dara.Shared.Contracts.Plugins;

public record ReleaseResponse(Guid Id, string Version, string Hash, DateTime UploadedAt);
