namespace Dara.Server.Modules.Plugins.Infrastructure.Files;

// where uploaded plugin files are kept; tests give a temporary folder
public sealed class PluginFilesOptions
{
    public string Folder { get; init; } = Path.Combine(AppContext.BaseDirectory, "plugin-files");
}
