using System.Text.RegularExpressions;
using Dara.Storage.Api.Configuration;

namespace Dara.Storage.Api.Files;

// the plugins of the server's own build (Plugins/<name>/ next to the program), read only under build/ of the plugins
// bucket: only the assembly named like its folder and its documentation, never a dependency or another .dll
public sealed class BuildPluginFiles
{
    private const string KeyPrefix = "build/";
    private const string AssemblyExtension = ".dll";
    private const string DocumentationExtension = ".documentation.json";

    private static readonly Regex FileName = new("^[A-Za-z0-9_-][A-Za-z0-9._-]*$", RegexOptions.Compiled);

    private readonly string _folder = Path.Combine(AppContext.BaseDirectory, "Plugins");
    private readonly StorageOptions _options;

    public BuildPluginFiles(StorageOptions options)
    {
        _options = options;
    }

    // no upload or delete at such a key
    public bool Contains(string bucket, string key)
    {
        return bucket == _options.PluginsBucket && key.StartsWith(KeyPrefix, StringComparison.OrdinalIgnoreCase);
    }

    // null when the name is not safe or there is no such file
    public string? FindPath(string key)
    {
        var file = key[KeyPrefix.Length..];
        if (!FileName.IsMatch(file))
            return null;

        var name = file.EndsWith(DocumentationExtension, StringComparison.Ordinal) ? file[..^DocumentationExtension.Length]
            : file.EndsWith(AssemblyExtension, StringComparison.Ordinal) ? file[..^AssemblyExtension.Length]
            : null;
        if (string.IsNullOrEmpty(name) || name.StartsWith('.'))
            return null;

        var path = Path.Combine(_folder, name, file);
        return File.Exists(path) ? path : null;
    }

    // empty for every other bucket
    public IEnumerable<(string Key, string Path)> List(string bucket)
    {
        if (bucket != _options.PluginsBucket || !Directory.Exists(_folder))
            yield break;

        foreach (var pluginFolder in Directory.EnumerateDirectories(_folder))
        {
            var name = Path.GetFileName(pluginFolder);
            foreach (var extension in new[] { AssemblyExtension, DocumentationExtension })
            {
                var key = KeyPrefix + name + extension;
                if (FindPath(key) is { } path)
                    yield return (key, path);
            }
        }
    }
}
