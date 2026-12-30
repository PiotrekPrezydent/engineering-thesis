namespace Dara.Contracts.Plugins.Responses;

// a release has no version number, its date and hash tell it apart; DocumentationId is its newest documentation
public record ReleaseResponse(Guid Id, string Hash, DateTime UploadedAt, Guid DocumentationId);
