using System.Security.Cryptography;
using Dara.Storage.Api.Configuration;

namespace Dara.Storage.Api.Files;

// the files of the objects on the disk
public sealed class ObjectStore
{
    private const int BufferBytes = 81920;

    private readonly StorageOptions _options;

    // held while an upload makes its folder and first file and while a delete removes an empty folder
    private readonly Lock _folderLock = new();

    public ObjectStore(StorageOptions options)
    {
        _options = options;
    }

    // null when the names are not safe
    public string? FindPath(string bucket, string key)
    {
        return ObjectNames.ResolvePath(_options.Root, bucket, key);
    }

    // no folder is an empty list; the files of running uploads are left out
    public IEnumerable<(string Key, string Path)> List(string bucket)
    {
        var folder = Path.Combine(_options.Root, bucket);
        if (!Directory.Exists(folder))
            yield break;

        foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (!ObjectNames.IsTemporary(path))
                yield return (Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/'), path);
        }
    }

    // sha-256 of the saved bytes; null when the content is over the limit, then nothing is saved. Written aside and
    // moved, so a reader never sees half a file
    public async Task<byte[]?> SaveAsync(string path, Stream content, CancellationToken cancellationToken)
    {
        var temporary = ObjectNames.TemporaryPath(path);
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long total = 0;
            await using (var file = CreateWithFolder(temporary))
            {
                var buffer = new byte[BufferBytes];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > _options.MaxObjectBytes)
                        return null;

                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            File.Move(temporary, path, overwrite: true);
            return hash.GetHashAndReset();
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    // also removes the folder of the last object in it; the folder of the bucket itself stays
    public void Delete(string path)
    {
        lock (_folderLock)
        {
            // the folder of a missing object may be missing too
            if (File.Exists(path))
                File.Delete(path);

            var folder = Path.GetDirectoryName(path)!;
            if (Path.GetDirectoryName(folder) != Path.TrimEndingDirectorySeparator(_options.Root))
                DeleteWhenEmpty(folder);
        }
    }

    // the new file keeps its folder from being removed as empty
    private FileStream CreateWithFolder(string path)
    {
        lock (_folderLock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return File.Create(path);
        }
    }

    // the object is gone already, so a folder that another program holds open just stays
    private static void DeleteWhenEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
