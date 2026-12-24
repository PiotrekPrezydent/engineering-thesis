namespace Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

// the documentation is the newest one of the release
public record ReleaseDto(Guid Id, string Hash, DateTime UploadedAt, Guid DocumentationId);
