namespace Dara.Server.Modules.Plugins.Application.Files;

// keeps the uploaded .dll files, the hash of a release is the name of its file; the server never runs them
public interface IPluginFileStore
{
    // the same hash twice keeps the first file, it has the same bytes
    Task SaveAsync(string hash, Stream content, CancellationToken cancellationToken = default);

    // null when there is no file with the hash
    Task<Stream?> OpenAsync(string hash, CancellationToken cancellationToken = default);
}
