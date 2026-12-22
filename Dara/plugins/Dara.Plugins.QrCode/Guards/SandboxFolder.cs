namespace Dara.Plugins.QrCode.Guards;

// the one folder of the device the plugin works in, created when missing; a name never leads out of it and no message
// shows where it lies
internal sealed class SandboxFolder
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _rootWithSeparator;

    public SandboxFolder(string root)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        _rootWithSeparator = Root + Path.DirectorySeparatorChar;
        FileOperationException.Guard("the working folder", () => Directory.CreateDirectory(Root));
    }

    public string Root { get; }

    // a file right in the folder: no absolute path, no .. and nothing outside the root
    public string ResolveFile(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || Path.IsPathRooted(name) || Path.GetFileName(name) != name)
            throw new ArgumentException($"{name} is not a file name in the working folder", nameof(name));

        var path = Path.GetFullPath(Path.Combine(Root, name));
        if (!path.StartsWith(_rootWithSeparator, PathComparison))
            throw new ArgumentException($"{name} is not a file name in the working folder", nameof(name));

        return path;
    }
}
