namespace Dara.Modules.Plugins.Domain.StorageServerScans;

// a file that cannot be a plugin; with another content, name or documentation it is another file, and a scan tries it again
public class RefusedFile : Entity
{
    public const int MaxReasonLength = 500;

    public RefusedFileId Id { get; private set; }

    public string FileKey { get; private set; }

    // the hashes the server listed, not counted from what it sent, so they fit its next list
    public string Hash { get; private set; }

    public string? DocumentationHash { get; private set; }

    // cut to MaxReasonLength
    public string Reason { get; private set; }

    public ServerFile File => new(FileKey, Hash, DocumentationHash);

    // ef core fills the properties
#pragma warning disable CS8618
    private RefusedFile() { }
#pragma warning restore CS8618

    private RefusedFile(ServerFile file, string reason)
    {
        Id = new RefusedFileId(Guid.NewGuid());
        FileKey = file.FileKey;
        Hash = file.Hash;
        DocumentationHash = file.DocumentationHash;
        Reason = Shorten(reason);
    }

    internal static RefusedFile Create(ServerFile file, string reason)
    {
        return new RefusedFile(file, reason);
    }

    // the text has names from the file, half of a surrogate pair at the cut would be no text
    private static string Shorten(string reason)
    {
        if (reason.Length <= MaxReasonLength)
        {
            return reason;
        }

        var length = char.IsHighSurrogate(reason[MaxReasonLength - 1]) ? MaxReasonLength - 1 : MaxReasonLength;
        return reason[..length];
    }
}
