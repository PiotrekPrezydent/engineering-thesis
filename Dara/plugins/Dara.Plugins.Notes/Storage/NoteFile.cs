using System.Text;
using Dara.Plugins.Notes.Guards;

namespace Dara.Plugins.Notes.Storage;

// one note as <slug>.md: the first line is "# <title>", the second "tags: a, b", then an empty line and the text; written
// through a temporary file, so a reader never sees half a note
internal sealed record NoteFile(string Title, IReadOnlyList<string> Tags, string Text)
{
    public const string Extension = ".md";

    private const string TitlePrefix = "# ";
    private const string TagsPrefix = "tags:";

    public string Content => $"{TitlePrefix}{Title}\n{TagsPrefix} {string.Join(", ", Tags)}\n\n{Text}";

    public static string FileNameOf(string title)
    {
        return Slug(title) + Extension;
    }

    // letters and digits in lower case, every other run of characters is one -
    public static string Slug(string title)
    {
        var slug = new StringBuilder(title.Length);
        foreach (var c in title.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
                slug.Append(c);
            else if (slug.Length > 0 && slug[^1] != '-')
                slug.Append('-');
        }

        var result = slug.ToString().TrimEnd('-');
        if (result.Length == 0)
            throw new ArgumentException($"the title {title} needs at least one letter or digit", nameof(title));

        return result;
    }

    // comma separated, trimmed, empty ones and repeats left out
    public static IReadOnlyList<string> ParseTags(string tags)
    {
        return tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool HasTag(string tag)
    {
        return Tags.Contains(tag.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    // null when there is no such file; a file without the two first lines of a note is not one
    public static NoteFile? Read(string path)
    {
        if (!File.Exists(path))
            return null;

        var lines = FileOperationException.Guard(Path.GetFileName(path), () => File.ReadAllText(path)).ReplaceLineEndings("\n").Split('\n', 3);
        if (lines.Length < 2
            || !lines[0].StartsWith(TitlePrefix, StringComparison.Ordinal)
            || !lines[1].StartsWith(TagsPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{Path.GetFileName(path)} is not a note");

        var text = lines.Length == 3 && lines[2].StartsWith('\n') ? lines[2][1..] : lines.ElementAtOrDefault(2) ?? "";
        return new NoteFile(lines[0][TitlePrefix.Length..].Trim(), ParseTags(lines[1][TagsPrefix.Length..]), text);
    }

    public void Write(string path)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        FileOperationException.Guard(Path.GetFileName(path), () =>
        {
            File.WriteAllText(temporary, Content);
            File.Move(temporary, path, true);
        });
    }
}
