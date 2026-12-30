namespace Dara.Plugins.Calendar.Configuration;

// the data folder of the plugin on this device: empty is Dara/plugin-data/<plugin> in the local application data, a
// relative folder lies in it; the same in the process of the client and in the isolated console
internal static class PluginDataFolder
{
    public static string Resolve(string configured, string pluginName)
    {
        var data = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "Dara",
            "plugin-data",
            pluginName);
        return string.IsNullOrWhiteSpace(configured) ? data : Path.GetFullPath(configured, data);
    }
}
