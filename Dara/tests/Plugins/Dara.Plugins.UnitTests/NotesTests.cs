namespace Dara.Plugins.UnitTests;

public sealed class NotesTests : IDisposable
{
    private readonly WorkingFolder _folder = new();
    private readonly Notes.Functions.Notes _notes = new();

    [Fact]
    public void AppendedTextIsReadBack()
    {
        _notes.AddNote("Shopping", "milk", "home", _folder.Path);
        _notes.AppendToNote("shopping", "bread", _folder.Path);

        Assert.Equal("# Shopping\ntags: home\n\nmilk\nbread", _notes.ReadNote("Shopping", _folder.Path));
        Assert.Throws<IOException>(() => _notes.AddNote("Shopping", "other", notesFolder: _folder.Path));
    }

    // both titles give the file c.md
    [Fact]
    public void NoteIsNeverTakenForOneWithASimilarTitle()
    {
        _notes.AddNote("C++", "pointers", notesFolder: _folder.Path);

        Assert.Throws<IOException>(() => _notes.AppendToNote("C#", "records", _folder.Path));
        Assert.Throws<IOException>(() => _notes.ReadNote("C#", _folder.Path));
        Assert.Throws<IOException>(() => _notes.AddNote("C#", "records", notesFolder: _folder.Path));
        Assert.EndsWith("\n\npointers", _notes.ReadNote("c++", _folder.Path));
    }

    [Fact]
    public void AppendingAtTheSameTimeLosesNoText()
    {
        Parallel.For(0, 20, i => _notes.AppendToNote("log", $"line {i}.", _folder.Path));

        var text = _notes.ReadNote("log", _folder.Path);
        Assert.All(Enumerable.Range(0, 20), i => Assert.Contains($"line {i}.", text));
    }

    public void Dispose() => _folder.Dispose();
}
