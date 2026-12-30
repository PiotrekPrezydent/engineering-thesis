using System.Reflection;
using System.Runtime.Loader;

namespace Dara.Clients.Sdk.Plugins.Loading;

// one collectible context per release (by hash): in the process of the app shared by the installations of that release,
// in the process of a plugin the one release of its installation. A plugin is one .dll that references only .NET, so
// every other assembly comes from the default context; the bytes are loaded from memory, so the file stays free to be
// removed
internal sealed class PluginLoadContext : AssemblyLoadContext
{
    private PluginLoadContext(string hash) : base($"plugin-{hash[..12]}", isCollectible: true)
    {
        Hash = hash;
    }

    public string Hash { get; }

    public Assembly Assembly { get; private set; } = null!;

    // loads the release and reads all its types once, so a broken image fails here and not in a call
    public static PluginLoadContext LoadRelease(string hash, byte[] bytes)
    {
        var context = new PluginLoadContext(hash);
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            context.Assembly = context.LoadFromStream(stream);
            _ = context.Assembly.GetTypes();
            return context;
        }
        catch
        {
            context.Unload();
            throw;
        }
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        return null;
    }
}
