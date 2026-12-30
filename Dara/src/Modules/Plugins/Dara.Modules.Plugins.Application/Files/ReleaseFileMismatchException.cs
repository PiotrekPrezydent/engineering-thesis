namespace Dara.Modules.Plugins.Application.Files;

// the file server gave bytes whose sha-256 or size differ from the release in the database, the api turns it into 502;
// the caller learns nothing about these bytes, the inner exception tells the log
public class ReleaseFileMismatchException : Exception
{
    public ReleaseFileMismatchException(string hash, string actualHash, long size)
        : base("The plugin file on the file storage server differs from the release",
            new InvalidDataException($"Plugin file {hash} has the sha-256 {actualHash} and {size} bytes on the server"))
    {
        Hash = hash;
        ActualHash = actualHash;
        Size = size;
    }

    public string Hash { get; }

    public string ActualHash { get; }

    public long Size { get; }
}
