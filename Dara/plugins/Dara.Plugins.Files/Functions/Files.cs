using System.ComponentModel.DataAnnotations;
using System.Text;
using Dara.Plugins.Files.Guards;

namespace Dara.Plugins.Files.Functions;

// sample plugin: text files in one folder of the device. The folder and the limits are hidden parameters fixed by the
// installation, so the model never sees them; an empty folder is dara-files of the temporary folder, a relative one lies in it
public class Files
{
    private const string NamePattern = @"^[\w\- ]+\.\w+$";

    public string CreateTextFile(
        [StringLength(100, MinimumLength = 1)] [RegularExpression(NamePattern)] string name,
        string content,
        bool overwrite = false,
        string rootFolder = "",
        int maxFileKilobytes = 512)
    {
        var bytes = Encoding.UTF8.GetByteCount(content);
        if (bytes > MaxBytes(maxFileKilobytes))
            throw new IOException($"{name} would be larger than {maxFileKilobytes} KB");

        var path = Folder(rootFolder).ResolveFile(name);
        if (!overwrite && File.Exists(path))
            throw new IOException($"{name} already exists");

        File.WriteAllText(path, content);
        Console.WriteLine($"created {name} ({bytes} bytes)");
        return $"created {name}";
    }

    public string ReadTextFile(
        [StringLength(100, MinimumLength = 1)] [RegularExpression(NamePattern)] string name,
        string rootFolder = "",
        int maxFileKilobytes = 512)
    {
        var file = new FileInfo(Folder(rootFolder).ResolveFile(name));
        if (!file.Exists)
            throw new FileNotFoundException($"{name} does not exist");

        if (file.Length > MaxBytes(maxFileKilobytes))
            throw new IOException($"{name} is larger than {maxFileKilobytes} KB");

        return File.ReadAllText(file.FullName);
    }

    public string ListFiles(
        [RegularExpression(@"^[\w\*\?\.\- ]+$")] string pattern = "*",
        string rootFolder = "")
    {
        // the pattern of the parameter lets no separator through; checked here too, a separator leads out of the folder
        if (pattern.IndexOfAny(['/', '\\']) >= 0)
            throw new ArgumentException($"{pattern} is not a pattern of file names", nameof(pattern));

        var names = Directory.EnumerateFiles(Folder(rootFolder).Root, pattern)
            .Select(Path.GetFileName)
            .Order(StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", names);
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
        file.Delete();
        Console.WriteLine($"deleted {name} ({bytes} bytes)");
        return true;
    }

    private static SandboxFolder Folder(string rootFolder)
    {
        return new SandboxFolder(Path.GetFullPath(rootFolder, Path.Combine(Path.GetTempPath(), "dara-files")));
    }

    // a limit below 1 KB is a broken installation, not an empty file
    private static long MaxBytes(int maxFileKilobytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFileKilobytes, 1);
        return maxFileKilobytes * 1024L;
    }
}
