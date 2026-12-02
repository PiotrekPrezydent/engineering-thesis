namespace Dara.Contracts.Plugins;

public record ReleaseResponse(Guid Id, string Version, string Hash, DateTime UploadedAt);
