namespace Dara.Modules.Plugins.Application.Files;

// the file server gave bytes whose sha-256 or size differ from the release in the database, the api turns it into 502
public class ReleaseFileMismatchException : Exception
{
    public ReleaseFileMismatchException(string hash, string actualHash, long size)
        : base($"Plugin file {hash} on the file storage server differs from the database (sha-256 {actualHash}, {size} bytes)")
    {
        Hash = hash;
        ActualHash = actualHash;
        Size = size;
    }

    public string Hash { get; }

    public string ActualHash { get; }

    public long Size { get; }
}
