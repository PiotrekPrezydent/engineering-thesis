namespace Dara.Modules.Plugins.Domain.StorageServerScans;

// one .dll as its server lists it, with the hash of the documentation file next to it; null without one
public record ServerFile(string FileKey, string Hash, string? DocumentationHash) : IValueObject;
