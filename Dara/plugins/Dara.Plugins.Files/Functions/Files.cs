using System.ComponentModel.DataAnnotations;
using System.Text;
using Dara.Plugins.Files.Configuration;
using Dara.Plugins.Files.Guards;

namespace Dara.Plugins.Files.Functions;

// sample plugin: text files in one folder of the device. The folder, the limits and the allowed extensions are hidden
// parameters fixed by the installation, so the model never sees them; an empty folder is the data folder of the plugin,
// a relative one lies in it
public class Files
{
    private const string NamePattern = @"^[\w\- ]+\.\w+$";

    // only data, nothing the system runs when somebody opens the file
    private const string DefaultExtensions = "txt,md,csv,tsv,json,xml,yaml,yml,log";

    // the largest file read must fit in the result of a call (256 KB) also when json escapes many of its characters
    private const int DefaultFileKilobytes = 64;

    public string CreateTextFile(
        [StringLength(100, MinimumLength = 1)] [RegularExpression(NamePattern)] string name,
        string content,
        bool overwrite = false,
        string rootFolder = "",
        int maxFileKilobytes = DefaultFileKilobytes,
        string allowedExtensions = DefaultExtensions)
    {
        CheckExtension(name, allowedExtensions);
        var bytes = Encoding.UTF8.GetBytes(content);
        if (bytes.Length > MaxBytes(maxFileKilobytes))
            throw new IOException($"{name} would be larger than {maxFileKilobytes} KB");

        var path = Folder(rootFolder).ResolveFile(name);
        FileOperationException.Guard(name, () =>
        {
            // without overwrite the system refuses an existing file, so of two calls at once only one creates it
            using var stream = new FileStream(path, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write);
            stream.Write(bytes);
        });
        Console.WriteLine($"created {name} ({bytes.Length} bytes)");
        return $"created {name}";
    }

    public string ReadTextFile(
        [StringLength(100, MinimumLength = 1)] [RegularExpression(NamePattern)] string name,
        string rootFolder = "",
        int maxFileKilobytes = DefaultFileKilobytes)
    {
        var file = new FileInfo(Folder(rootFolder).ResolveFile(name));
        if (!file.Exists)
            throw new FileNotFoundException($"{name} does not exist");

        if (file.Length > MaxBytes(maxFileKilobytes))
            throw new IOException($"{name} is larger than {maxFileKilobytes} KB");

        return FileOperationException.Guard(name, () => File.ReadAllText(file.FullName));
    }

    public string ListFiles(
        [RegularExpression(@"^[\w\*\?\.\- ]+$")] string pattern = "*",
        string rootFolder = "",
        int maxFiles = 200)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFiles, 1);

        // the pattern of the parameter lets no separator through; checked here too, a separator leads out of the folder
        if (pattern.IndexOfAny(['/', '\\']) >= 0)
            throw new ArgumentException($"{pattern} is not a pattern of file names", nameof(pattern));

        var root = Folder(rootFolder).Root;
        var names = FileOperationException.Guard("the working folder", () => Directory.EnumerateFiles(root, pattern)
            .Select(Path.GetFileName)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList());
        var shown = string.Join(", ", names.Take(maxFiles));
        return names.Count > maxFiles ? $"{shown} ... and {names.Count - maxFiles} more" : shown;
    }

    public bool DeleteFile(
        [StringLength(100, MinimumLength = 1)] [RegularExpression(NamePattern)] string name,
        string rootFolder = "",
        bool allowDelete = true)
    {
        if (!allowDelete)
            throw new InvalidOperationException("deleting files is turned off on this device");

        var file = new FileInfo(Folder(rootFolder).ResolveFile(name));
        if (!file.Exists)
            return false;

        var bytes = file.Length;
        FileOperationException.Guard(name, file.Delete);
        Console.WriteLine($"deleted {name} ({bytes} bytes)");
        return true;
    }

    private static SandboxFolder Folder(string rootFolder)
    {
        return new SandboxFolder(PluginDataFolder.Resolve(rootFolder, "Files"));
    }

    private static void CheckExtension(string name, string allowedExtensions)
    {
        var allowed = allowedExtensions.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(extension => extension.TrimStart('.'))
            .ToList();
        if (!allowed.Contains(Path.GetExtension(name).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException($"{name} has an extension this device does not allow, allowed: {string.Join(", ", allowed)}", nameof(name));
    }

    // a limit below 1 KB is a broken installation, not an empty file
    private static long MaxBytes(int maxFileKilobytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFileKilobytes, 1);
        return maxFileKilobytes * 1024L;
    }
}
