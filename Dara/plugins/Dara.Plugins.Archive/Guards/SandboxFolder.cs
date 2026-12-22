namespace Dara.Plugins.Archive.Guards;

// the one folder of the device the plugin works in, created when missing; a name never leads out of it and no message
// shows where it lies
internal sealed class SandboxFolder
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public SandboxFolder(string root)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        FileOperationException.Guard("the working folder", () => Directory.CreateDirectory(Root));
    }

    public string Root { get; }

    // a folder under the root, empty is the root itself
    public string Resolve(string relative)
    {
        return Within(Root, relative);
    }

    // a file right in the folder
    public string ResolveFile(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name)
            throw new ArgumentException($"{name} is not a file name in the working folder", nameof(name));

        return Within(Root, name);
    }

    // a path under any folder: no absolute path, no .. and nothing outside the folder; empty is the folder itself
    public static string Within(string folder, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return folder;

        if (Path.IsPathRooted(relative) || relative.Split('/', '\\').Contains(".."))
            throw new ArgumentException($"{relative} leads out of its folder", nameof(relative));

        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(folder, relative)));
        if (!path.Equals(folder, PathComparison) && !path.StartsWith(folder + Path.DirectorySeparatorChar, PathComparison))
            throw new ArgumentException($"{relative} leads out of its folder", nameof(relative));

        return path;
    }
}
