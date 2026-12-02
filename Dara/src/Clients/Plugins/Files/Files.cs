using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Clients.Plugins.Files;

// sample plugin: text files in one folder of the device. The folder comes from the variable of the installation
// (the seed binds it as fixed, so the model never sees it); a relative folder lies in dara-files of the temporary
// folder, an empty one is dara-files itself, and a missing folder is created
public class Files
{
    private const string FolderDescription = "Folder of the files on this device, relative to dara-files in the temporary folder";
    private const string NamePattern = @"^[\w\- ]+\.\w+$";

    [Description("Creates a text file")]
    public string CreateTextFile(
        [Description("Name of the new file with its extension")]
        [StringLength(100, MinimumLength = 1)]
        [RegularExpression(NamePattern)]
        string name,
        [Description("Text written to the file")] string content,
        [Description("Whether an existing file with this name is replaced")] bool overwrite = false,
        [Description(FolderDescription)] string folder = "")
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(CreateTextFile)}",
            (nameof(name), name), (nameof(content), content), (nameof(overwrite), overwrite), (nameof(folder), folder));

        var path = FilePath(folder, name);
        if (!overwrite && File.Exists(path))
            throw new IOException($"{name} already exists");

        File.WriteAllText(path, content);
        return $"created {name}";
    }

    [Description("Reads the text of a file")]
    public string ReadTextFile(
        [Description("Name of the file with its extension")]
        [StringLength(100, MinimumLength = 1)]
        [RegularExpression(NamePattern)]
        string name,
        [Description(FolderDescription)] string folder = "")
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(ReadTextFile)}", (nameof(name), name), (nameof(folder), folder));

        var path = FilePath(folder, name);
        if (!File.Exists(path))
            throw new FileNotFoundException($"{name} does not exist");

        return File.ReadAllText(path);
    }

    [Description("Lists the names of the files, separated by commas")]
    public string ListFiles(
        [Description("Search pattern, for example *.txt")] [RegularExpression(@"^[\w\*\?\.\- ]+$")] string pattern = "*",
        [Description(FolderDescription)] string folder = "")
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(ListFiles)}", (nameof(pattern), pattern), (nameof(folder), folder));

        var names = Directory.EnumerateFiles(Folder(folder), pattern)
            .Select(Path.GetFileName)
            .Order(StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", names);
    }

    [Description("Deletes a file, false when there was no such file")]
    public bool DeleteFile(
        [Description("Name of the file with its extension")]
        [StringLength(100, MinimumLength = 1)]
        [RegularExpression(NamePattern)]
        string name,
        [Description(FolderDescription)] string folder = "")
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(DeleteFile)}", (nameof(name), name), (nameof(folder), folder));

        var path = FilePath(folder, name);
        if (!File.Exists(path))
            return false;

        File.Delete(path);
        return true;
    }

    // the pattern of the name lets no path separator through; checked here too, the plugin may be called without the server
    private static string FilePath(string folder, string name)
    {
        if (name is "" or "." or ".." || Path.GetFileName(name) != name)
            throw new ArgumentException($"{name} is not a file name", nameof(name));

        return Path.Combine(Folder(folder), name);
    }

    private static string Folder(string folder)
    {
        var path = Path.GetFullPath(folder, Path.Combine(Path.GetTempPath(), "dara-files"));
        Directory.CreateDirectory(path);
        return path;
    }
}
