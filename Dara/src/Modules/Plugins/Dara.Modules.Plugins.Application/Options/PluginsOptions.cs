namespace Dara.Modules.Plugins.Application.Options;

public record PluginsOptions
{
    // how often the default file storage server is asked for its own plugin files; a server of an account is asked after its
    // registration, after a change of its connection and when its owner wants it
    public TimeSpan StorageServerScanInterval { get; init; } = TimeSpan.FromMinutes(10);

    // the shortest time between two scans of one server, whoever asked for them
    public TimeSpan StorageServerScanCooldown { get; init; } = TimeSpan.FromMinutes(1);

    // a scan queues at most this many new files, the next scan takes the rest
    public int MaxImportsPerScan { get; init; } = 200;

    // the largest file read from a file storage server, at least Plugins:MaxUploadBytes of the host
    public long MaxFileBytes { get; init; } = 20 * 1024 * 1024;

    // the time of one whole file, because the timeout of the http client ends with the headers
    public TimeSpan FileReadTimeout { get; init; } = TimeSpan.FromMinutes(2);
}
