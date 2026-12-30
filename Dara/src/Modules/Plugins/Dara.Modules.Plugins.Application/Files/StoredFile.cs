namespace Dara.Modules.Plugins.Application.Files;

// one file a server lists, the hash is its sha-256 in lowercase hex
public record StoredFile(string FileKey, string Hash);
