using System.ComponentModel.DataAnnotations;
using System.Text;
using Dara.Plugins.Notes.Configuration;
using Dara.Plugins.Notes.Guards;
using Dara.Plugins.Notes.Storage;

namespace Dara.Plugins.Notes.Functions;

// sample plugin: Markdown notes with tags in one folder of the device, a natural place for the results of other plugins.
// The folder and the limits are hidden parameters fixed by the installation; an empty folder is the data folder of the
// plugin, a relative one lies in it. The writes to a folder go one at a time, also from two processes of the device, so
// appending never loses text
public class Notes
{
    private const int MaxTitleLength = 120;
    private const int FragmentLength = 80;
    private static readonly char[] LineBreaks = ['\r', '\n'];
    private static readonly char[] Spaces = [' ', '\t', '\r', '\n'];

    public string AddNote(
        [StringLength(MaxTitleLength, MinimumLength = 1)] string title,
        string text,
        string tags = "",
        string notesFolder = "",
        int maxNoteKilobytes = 64)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxNoteKilobytes, 1);
        var note = new NoteFile(CheckTitle(title), NoteFile.ParseTags(CheckOneLine(tags, nameof(tags))), text);
        var folder = Folder(notesFolder);
        var path = folder.ResolveFile(NoteFile.FileNameOf(note.Title));
        using (NotesLock.Take(folder.Root))
        {
            if (Find(path, note.Title) is { } existing)
                throw new IOException($"the note {existing.Title} already exists");

            Save(note, path, maxNoteKilobytes);
        }

        return $"saved {note.Title}";
    }

    public string AppendToNote(
        [StringLength(MaxTitleLength, MinimumLength = 1)] string title,
        string text,
        string notesFolder = "",
        int maxNoteKilobytes = 64)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxNoteKilobytes, 1);
        var checkedTitle = CheckTitle(title);
        var folder = Folder(notesFolder);
        var path = folder.ResolveFile(NoteFile.FileNameOf(checkedTitle));
        using (NotesLock.Take(folder.Root))
        {
            var existing = Find(path, checkedTitle);
            var note = existing is null ? new NoteFile(checkedTitle, [], text) : existing with { Text = Join(existing.Text, text) };
            Save(note, path, maxNoteKilobytes);
            return existing is null ? $"created {note.Title}" : $"appended to {note.Title}";
        }
    }

    public string ReadNote([StringLength(MaxTitleLength, MinimumLength = 1)] string title, string notesFolder = "")
    {
        var checkedTitle = CheckTitle(title);
        var path = Folder(notesFolder).ResolveFile(NoteFile.FileNameOf(checkedTitle));
        var note = Find(path, checkedTitle) ?? throw new FileNotFoundException($"there is no note {title}");
        return note.Content;
    }

    public string SearchNotes(
        [StringLength(100, MinimumLength = 2)] string query,
        string tag = "",
        string notesFolder = "",
        int maxResults = 20)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxResults, 1);
        var words = query.Split(Spaces, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            throw new ArgumentException("the query needs at least one word", nameof(query));

        var hits = ReadAll(Folder(notesFolder), tag)
            .Where(note => words.All(word => Contains(note, word)))
            .Select(note => $"{note.Title}: {Fragment(note.Text, words)}");
        return Lines(hits, maxResults, string.IsNullOrWhiteSpace(tag) ? $"no note contains {query}" : $"no note with the tag {tag} contains {query}");
    }

    public string ListNotes(string tag = "", string notesFolder = "", int maxResults = 20)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxResults, 1);
        var titles = ReadAll(Folder(notesFolder), tag).Select(note => note.Title);
        return Lines(titles, maxResults, string.IsNullOrWhiteSpace(tag) ? "there are no notes" : $"no note has the tag {tag}");
    }

    private static SandboxFolder Folder(string notesFolder)
    {
        return new SandboxFolder(PluginDataFolder.Resolve(notesFolder, "Notes"));
    }

    // titles that differ only in signs share a file name, like C++ and C#: a note is never taken for the other one
    private static NoteFile? Find(string path, string title)
    {
        var note = NoteFile.Read(path);
        if (note is not null && !note.Title.Equals(title, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"{title} is too much like the title of the note {note.Title}, use that title or a more different one");

        return note;
    }

    private static string CheckTitle(string title)
    {
        var trimmed = CheckOneLine(title, nameof(title)).Trim();
        if (trimmed.Length is 0 or > MaxTitleLength)
            throw new ArgumentException($"a title has 1 to {MaxTitleLength} characters", nameof(title));

        return trimmed;
    }

    // the title and the tags are lines of the note file
    private static string CheckOneLine(string value, string name)
    {
        if (value.IndexOfAny(LineBreaks) >= 0)
            throw new ArgumentException($"{name} must be one line", name);

        return value;
    }

    // the whole note after the change counts against the limit
    private static void Save(NoteFile note, string path, int maxNoteKilobytes)
    {
        if (Encoding.UTF8.GetByteCount(note.Content) > maxNoteKilobytes * 1024L)
            throw new IOException($"the note {note.Title} would be larger than {maxNoteKilobytes} KB");

        note.Write(path);
        Console.WriteLine($"saved {note.Title}: {note.Text.Length} characters in {Path.GetFileName(path)}");
    }

    private static string Join(string text, string more)
    {
        return text.Length == 0 || text.EndsWith('\n') ? text + more : text + "\n" + more;
    }

    // newest first; files of the folder that are not notes are left out
    private static IEnumerable<NoteFile> ReadAll(SandboxFolder folder, string tag)
    {
        var files = FileOperationException.Guard("the folder of the notes", () => new DirectoryInfo(folder.Root)
            .EnumerateFiles("*" + NoteFile.Extension)
            .Where(file => file.Extension.Equals(NoteFile.Extension, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ToList());
        foreach (var file in files)
        {
            NoteFile? note;
            try
            {
                note = NoteFile.Read(file.FullName);
            }
            catch (InvalidDataException)
            {
                continue;
            }

            if (note is not null && (string.IsNullOrWhiteSpace(tag) || note.HasTag(tag)))
                yield return note;
        }
    }

    private static bool Contains(NoteFile note, string word)
    {
        return note.Title.Contains(word, StringComparison.OrdinalIgnoreCase)
               || note.Tags.Any(tag => tag.Contains(word, StringComparison.OrdinalIgnoreCase))
               || note.Text.Contains(word, StringComparison.OrdinalIgnoreCase);
    }

    // one line around the first word found in the text, or the start of the text when the words are in the title or tags
    private static string Fragment(string text, string[] words)
    {
        var found = words.Select(word => text.IndexOf(word, StringComparison.OrdinalIgnoreCase)).Where(index => index >= 0).DefaultIfEmpty(0).Min();
        var start = Math.Max(0, found - FragmentLength / 4);
        var length = Math.Min(FragmentLength, text.Length - start);
        var fragment = text.Substring(start, length).ReplaceLineEndings(" ").Trim();
        if (fragment.Length == 0)
            return "(no text)";

        return (start > 0 ? "..." : "") + fragment + (start + length < text.Length ? "..." : "");
    }

    private static string Lines(IEnumerable<string> lines, int maxResults, string none)
    {
        var all = lines.ToList();
        if (all.Count == 0)
            return none;

        var shown = string.Join("\n", all.Take(maxResults));
        return all.Count > maxResults ? $"{shown}\n... and {all.Count - maxResults} more" : shown;
    }
}
