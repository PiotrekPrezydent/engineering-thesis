namespace Dara.Modules.Plugins.Application.Options;

public record PluginsOptions
{
    // a file storage server is asked for its own plugin files at most this often, and only when someone looks at it
    public TimeSpan StorageServerScanInterval { get; init; } = TimeSpan.FromMinutes(10);
}
