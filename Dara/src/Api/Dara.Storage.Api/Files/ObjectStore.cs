using System.Security.Cryptography;
using Dara.Storage.Api.Configuration;

namespace Dara.Storage.Api.Files;

// the files of the objects on the disk
public sealed class ObjectStore
{
    private const int BufferBytes = 81920;

    private readonly StorageOptions _options;
    private readonly ILogger<ObjectStore> _logger;

    // held for every short step on names (open, create, replace, delete, list), never while bytes are read or written:
    // a replaced object is missing for a moment and an upload needs its folder to stay
    private readonly Lock _namesLock = new();

    public ObjectStore(StorageOptions options, ILogger<ObjectStore> logger)
    {
        _options = options;
        _logger = logger;
    }

    // null when the names are not safe
    public string? FindPath(string bucket, string key)
    {
        return ObjectNames.ResolvePath(_options.Root, bucket, key);
    }

    // no folder is an empty list; the files of running uploads are left out, and a file somebody put into the folder with a name
    // no request can give (a capital letter, a space), because its reader would never get it
    public IReadOnlyList<(string Key, string Path)> List(string bucket)
    {
        var files = FilesOf(bucket).ToLookup(file => FindPath(bucket, file.Key) is not null);
        foreach (var (key, _) in files[false])
            _logger.LogWarning("The file {Key} of the bucket {Bucket} is not listed, its name is no valid key", key, bucket);

        return files[true].ToList();
    }

    private List<(string Key, string Path)> FilesOf(string bucket)
    {
        var folder = Path.Combine(_options.Root, bucket);
        lock (_namesLock)
        {
            if (!Directory.Exists(folder))
                return [];

            return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(path => !ObjectNames.IsTemporary(path))
                .Select(path => (Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/'), path))
                .ToList();
        }
    }

    // null when there is no such object
    public async Task<StoredObject?> OpenAsync(string path, CancellationToken cancellationToken)
    {
        FileStream file;
        lock (_namesLock)
        {
            if (!File.Exists(path))
                return null;

            // without sharing deletes windows refuses to replace or delete an object somebody downloads
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, BufferBytes, useAsync: true);
        }

        return await StoredObject.ReadAsync(file, cancellationToken);
    }

    // a and a/b cannot both be objects: on the disk a would be a file and a folder
    public bool IsTaken(string path)
    {
        if (Directory.Exists(path))
            return true;

        for (var folder = Path.GetDirectoryName(path); folder != null && folder.Length > _options.Root.Length; folder = Path.GetDirectoryName(folder))
        {
            if (File.Exists(folder))
                return true;
        }

        return false;
    }

    // sha-256 of the saved bytes; null when the content is over the limit, then nothing is saved. Written aside and then
    // put in place, so a reader never sees half a file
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

            PutInPlace(temporary, path);
            return hash.GetHashAndReset();
        }
        finally
        {
            // only there when the upload was refused or cut off
            DeleteWithEmptyFolder(temporary);
        }
    }

    public void Delete(string path)
    {
        DeleteWithEmptyFolder(path);
    }

    // also removes the folder of the last file in it; the folder of the bucket itself stays
    private void DeleteWithEmptyFolder(string path)
    {
        lock (_namesLock)
        {
            // the folder of a missing file may be missing too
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
        lock (_namesLock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return File.Create(path);
        }
    }

    // windows refuses a move over a file that is being read but lets it be renamed, so the old content steps aside and its
    // readers keep it. File.Replace does the same with a name made of the clock, and quick uploads of one object meet on it
    private void PutInPlace(string temporary, string path)
    {
        lock (_namesLock)
        {
            if (!File.Exists(path))
            {
                File.Move(temporary, path);
                return;
            }

            var old = ObjectNames.TemporaryPath(path);
            File.Move(path, old);
            try
            {
                File.Move(temporary, path);
            }
            catch
            {
                File.Move(old, path);
                throw;
            }

            DeleteReplaced(old);
        }
    }

    // the new content is in place, so a program that holds the old one does not fail the upload
    private static void DeleteReplaced(string old)
    {
        try
        {
            File.Delete(old);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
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
