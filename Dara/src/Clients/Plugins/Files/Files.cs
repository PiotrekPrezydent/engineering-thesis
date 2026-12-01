using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Clients.Plugins.Files;

// sample plugin: files in the documents folder of the device
public class Files
{
    [Description("Creates a text file in the documents folder")]
    public string CreateTextFile(
        [Description("Name of the new file with its extension")]
        [StringLength(100, MinimumLength = 1)]
        [RegularExpression(@"^[\w\- ]+\.\w+$")]
        string name,
        [Description("Text written to the file")] string content,
        [Description("Whether an existing file with this name is replaced")] bool overwrite = false)
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(CreateTextFile)}",
            (nameof(name), name), (nameof(content), content), (nameof(overwrite), overwrite));
        return $"created {name}";
    }

    [Description("Lists the files of a folder in the documents folder")]
    public string ListFiles(
        [Description("Folder inside the documents folder, empty for the documents folder itself")] string folder = "",
        [Description("Search pattern, for example *.txt")] [RegularExpression(@"^[\w\*\?\.\- ]+$")] string pattern = "*")
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(ListFiles)}", (nameof(folder), folder), (nameof(pattern), pattern));
        return "notes.txt, plan.docx";
    }

    [Description("Moves a file of the documents folder to the recycle bin")]
    public bool DeleteFile([Description("Name of the file in the documents folder")] [StringLength(100, MinimumLength = 1)] string name)
    {
        ConsoleWindow.Show($"{nameof(Files)}.{nameof(DeleteFile)}", (nameof(name), name));
        return true;
    }
}
