namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record ReleaseDto(Guid Id, string Version, string Hash, DateTime UploadedAt);
