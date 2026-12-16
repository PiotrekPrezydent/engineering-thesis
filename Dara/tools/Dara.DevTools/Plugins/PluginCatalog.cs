using System.Reflection;
using System.Runtime.Loader;

namespace Dara.DevTools.Plugins;

// the build of a plugin in artifacts/plugins/<plugin>/<configuration>/<framework>/<plugin>.dll
public sealed record PluginBuild(string Name, string DllPath);

// a function as the server and the client see it (Dara.Clients.Sdk FunctionResolver): the only public instance method
// of its name in a public, concrete, non-generic class with a public constructor without parameters
public sealed record PluginFunction(Type Type, MethodInfo Method)
{
    public string Name => $"{Type.Name}.{Method.Name}";
}

// the plugins built in artifacts/ and their functions; a plugin is loaded from its bytes into a collectible context,
// so the file stays free for the next build. Its documentation lies next to its project
public static class PluginCatalog
{
    public static IReadOnlyList<PluginBuild> Find(string pluginBuilds)
    {
        if (!Directory.Exists(pluginBuilds))
            return [];

        var builds = new List<PluginBuild>();
        foreach (var plugin in Directory.EnumerateDirectories(pluginBuilds).Order())
        {
            var name = Path.GetFileName(plugin);
            var newest = Directory.EnumerateDirectories(plugin)
                .Where(d => Path.GetFileName(d) != "obj")
                .SelectMany(d => Directory.EnumerateFiles(d, $"{name}.dll", SearchOption.AllDirectories))
                .MaxBy(File.GetLastWriteTimeUtc);
            if (newest is not null)
                builds.Add(new PluginBuild(name, newest));
        }

        return builds;
    }

    // Dara/plugins/<plugin>/<plugin>.documentation.json, the Documentation of an upload; null when the plugin has none
    public static string? DocumentationFile(string pluginSources, PluginBuild build)
    {
        var file = Path.Combine(pluginSources, build.Name, $"{build.Name}.documentation.json");
        return File.Exists(file) ? file : null;
    }

    public static AssemblyLoadContext Load(PluginBuild build, out Assembly assembly)
    {
        var context = new AssemblyLoadContext($"devtools-{build.Name}", isCollectible: true);
        using var stream = new MemoryStream(File.ReadAllBytes(build.DllPath), writable: false);
        assembly = context.LoadFromStream(stream);
        return context;
    }

    public static IReadOnlyList<PluginFunction> FunctionsOf(Assembly assembly)
    {
        return FunctionsOf(assembly.GetExportedTypes());
    }

    public static IReadOnlyList<PluginFunction> FunctionsOf(IEnumerable<Type> types)
    {
        return types
            .Where(t => t.IsPublic || t.IsNestedPublic)
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition && t.GetConstructor(Type.EmptyTypes) is not null)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.DeclaringType != typeof(object) && !m.IsSpecialName && !m.IsGenericMethodDefinition)
                .GroupBy(m => m.Name)
                .Where(g => g.Count() == 1)
                .Select(g => new PluginFunction(t, g.Single())))
            .OrderBy(f => f.Name)
            .ToList();
    }
}
