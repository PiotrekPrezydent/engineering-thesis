using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Plugins.Application.FileStorageServers;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.Files;

// files of releases on the server of their plugin and the own files of a server, through the handler of the server type;
// a server can be anybody's, so every file has a limit of bytes and of time
public class ReleaseFileStorage
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IFileStorageHandlers _handlers;
    private readonly ISecretProtector _protector;
    private readonly PluginsOptions _options;
    private readonly List<(Guid ServerId, string FileKey)> _sentFiles = [];

    public ReleaseFileStorage(IFileStorageServerRepository servers, IFileStorageHandlers handlers, ISecretProtector protector, PluginsOptions options)
    {
        _servers = servers;
        _handlers = handlers;
        _protector = protector;
        _options = options;
    }

    // release files sent in this scope, also when the server did not confirm one
    public IReadOnlyList<(Guid ServerId, string FileKey)> SentFiles => _sentFiles;

    public async Task UploadAsync(Plugin plugin, PluginRelease release, byte[] content, CancellationToken cancellationToken = default)
    {
        var server = await _servers.GetByIdAsync(plugin.ServerId);

        _sentFiles.Add((server.Id.Value, release.FileKey));
        await using var stream = new MemoryStream(content, writable: false);
        await _handlers.For(server.ServerTypeName).UploadAsync(InfoOf(server), release.FileKey, stream, cancellationToken);
    }

    // the file of the release in a temporary file that goes when the stream is disposed, so the whole file is never in
    // memory; the sha-256 is counted while it is copied and a file that differs from the release never leaves here
    // (ReleaseFileMismatchException). Null when the server has no file for the release
    public async Task<Stream?> OpenVerifiedAsync(Plugin plugin, PluginRelease release, CancellationToken cancellationToken = default)
    {
        var server = await _servers.GetByIdAsync(plugin.ServerId);

        var copy = new FileStream(Path.Combine(Path.GetTempPath(), $"dara-release-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite,
            FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            if (!await CopyAsync(server, release.FileKey, copy, hash, cancellationToken))
            {
                await copy.DisposeAsync();
                return null;
            }

            var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (actual != release.Hash)
            {
                throw new ReleaseFileMismatchException(release.Hash, actual, copy.Length);
            }

            copy.Position = 0;
            return copy;
        }
        catch
        {
            await copy.DisposeAsync();
            throw;
        }
    }

    // the whole file, for a scan that reads an assembly or its documentation; null when the server has no file with the key
    public async Task<byte[]?> ReadAsync(FileStorageServer server, string fileKey, CancellationToken cancellationToken = default)
    {
        using var copy = new MemoryStream();
        return await CopyAsync(server, fileKey, copy, hash: null, cancellationToken) ? copy.ToArray() : null;
    }

    // the copies Dara keeps of every release of the plugin (users/<owner>/<plugin>/), never a file of the server's own;
    // a file already gone is no error
    public async Task DeleteReleaseFilesAsync(Plugin plugin, CancellationToken cancellationToken = default)
    {
        var server = await _servers.GetByIdAsync(plugin.ServerId);
        var handler = _handlers.For(server.ServerTypeName);

        foreach (var release in plugin.Releases)
        {
            await handler.DeleteAsync(InfoOf(server), release.FileKey, cancellationToken);
        }
    }

    // a file already gone is no error
    public async Task DeleteAsync(FileStorageServer server, string fileKey, CancellationToken cancellationToken = default)
    {
        await _handlers.For(server.ServerTypeName).DeleteAsync(InfoOf(server), fileKey, cancellationToken);
    }

    // the uploaded files already belong to plugins, nobody looks for new ones among them
    public async Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServer server, CancellationToken cancellationToken = default)
    {
        return await _handlers.For(server.ServerTypeName).ListAsync(InfoOf(server), PluginRelease.UploadsFolder, cancellationToken);
    }

    // credentials of another key or of another server never become readable, their owner enters them again
    private FileStorageServerInfo InfoOf(FileStorageServer server)
    {
        try
        {
            return new FileStorageServerInfo(server.Id.Value, server.Name, server.ServerTypeName, server.Url, _protector.UnprotectAuthConfig(server));
        }
        catch (CryptographicException exception)
        {
            throw new FileStorageUnavailableException(server.Name, "its saved credentials cannot be read, they must be entered again", exception);
        }
    }

    // the only way a file of a server comes in; false when the server has no file with the key
    private async Task<bool> CopyAsync(FileStorageServer server, string fileKey, Stream target, IncrementalHash? hash, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.FileReadTimeout);
        try
        {
            await using var source = await _handlers.For(server.ServerTypeName).OpenAsync(InfoOf(server), fileKey, timeout.Token);
            if (source is null)
            {
                return false;
            }

            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, timeout.Token)) > 0)
            {
                total += read;
                if (total > _options.MaxFileBytes)
                {
                    throw new ServerFileTooLargeException(server.Name, _options.MaxFileBytes);
                }

                hash?.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
            }

            return true;
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new FileStorageUnavailableException(server.Name, $"file not read within {_options.FileReadTimeout}", exception);
        }
    }
}
