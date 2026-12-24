namespace Dara.Modules.Plugins.Application.Options;

public record PluginsOptions
{
    // a file storage server is asked for its own plugin files at most this often, and only when someone looks at it
    public TimeSpan StorageServerScanInterval { get; init; } = TimeSpan.FromMinutes(10);

    // a scan queues at most this many new files, the next scan takes the rest
    public int MaxImportsPerScan { get; init; } = 200;

    // the largest file read from a file storage server, at least Plugins:MaxUploadBytes of the host
    public long MaxFileBytes { get; init; } = 20 * 1024 * 1024;

    // the time of one whole file, because the timeout of the http client ends with the headers
    public TimeSpan FileReadTimeout { get; init; } = TimeSpan.FromMinutes(2);
}
