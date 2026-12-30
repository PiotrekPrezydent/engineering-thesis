using System.Security.Cryptography;
using System.Text;
using Dara.Measurements.Common;

namespace Dara.Measurements.Series;

// one csv of a series: rows are only added, and the recorded length and hash tell whether somebody else changed them
public sealed class SeriesFile : IDisposable
{
    private readonly FileStream _stream;
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    private SeriesFile(FileStream stream)
    {
        _stream = stream;
    }

    public FileState State => new(_stream.Length, Convert.ToHexString(_hash.GetCurrentHash()));

    public static SeriesFile Create(string path, string header)
    {
        var file = new SeriesFile(new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read));
        file.Append(header);
        return file;
    }

    // rows after the recorded length are what an interrupted unit left, they go away; anything else that differs is refused
    public static SeriesFile Reopen(string path, FileState recorded)
    {
        if (!File.Exists(path))
            throw new Refusal($"{path} is missing, the series cannot go on without it");

        var file = new SeriesFile(new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read));
        try
        {
            if (file._stream.Length < recorded.Bytes)
                throw new Refusal($"{path} is shorter than the series recorded, it was changed by hand");

            var left = recorded.Bytes;
            var buffer = new byte[1 << 20];
            while (left > 0)
            {
                var read = file._stream.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                file._hash.AppendData(buffer, 0, read);
                left -= read;
            }

            if (file._hash.GetCurrentHash() is var hash && Convert.ToHexString(hash) != recorded.Sha256)
                throw new Refusal($"{path} differs from what the series recorded, it was changed by hand");

            file._stream.SetLength(recorded.Bytes);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    // the finished rows for a reader; a series that is still running may add more behind them
    public static Stream ReadRecorded(string path, FileState recorded)
    {
        if (!File.Exists(path))
            throw new Refusal($"{path} is missing");

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var bytes = new byte[recorded.Bytes];
        if (stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) < bytes.Length || Convert.ToHexString(SHA256.HashData(bytes)) != recorded.Sha256)
            throw new Refusal($"{path} differs from what the series recorded, it was changed by hand");

        return new MemoryStream(bytes, writable: false);
    }

    public void Append(string rows)
    {
        var bytes = Encoding.UTF8.GetBytes(rows);
        _stream.Write(bytes);
        _stream.Flush(flushToDisk: true);
        _hash.AppendData(bytes);
    }

    public void Dispose()
    {
        _stream.Dispose();
        _hash.Dispose();
    }
}

public sealed record FileState(long Bytes, string Sha256);
