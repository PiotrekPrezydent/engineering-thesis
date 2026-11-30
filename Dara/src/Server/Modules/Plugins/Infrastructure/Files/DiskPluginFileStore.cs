using Dara.Server.Modules.Plugins.Application.Files;

namespace Dara.Server.Modules.Plugins.Infrastructure.Files;

// one file per release in one folder, the file name is the lowercase hash
public sealed class DiskPluginFileStore : IPluginFileStore
{
    private readonly PluginFilesOptions _options;

    public DiskPluginFileStore(PluginFilesOptions options)
    {
        _options = options;
    }

    public async Task SaveAsync(string hash, Stream content, CancellationToken cancellationToken = default)
    {
        var path = PathOf(hash);
        if (File.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(_options.Folder);

        // written aside and moved, so a reader never sees half a file
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        await using (var file = File.Create(temporary))
        {
            await content.CopyToAsync(file, cancellationToken);
        }

        try
        {
            File.Move(temporary, path);
        }
        catch (IOException) when (File.Exists(path))
        {
            File.Delete(temporary);
        }
    }

    public Task<Stream?> OpenAsync(string hash, CancellationToken cancellationToken = default)
    {
        var path = PathOf(hash);

        return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }

    // only a sha-256 in hex reaches the disk, so a hash never points outside the folder
    private string PathOf(string hash)
    {
        if (hash.Length != 64 || !hash.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("Hash must be a sha-256 written as 64 hex characters", nameof(hash));
        }

        return Path.Combine(_options.Folder, hash.ToLowerInvariant());
    }
}
