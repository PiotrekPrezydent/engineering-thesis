using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Dara.Plugins.UnitTests;

public sealed class ArchiveTests : IDisposable
{
    private readonly WorkingFolder _folder = new();
    private readonly Archive.Functions.Archive _archive = new();

    [Fact]
    public void PackedFolderUnpacksToTheSameFiles()
    {
        _folder.Write("photos/a.txt", "a");
        _folder.Write("photos/2026/b.txt", "bb");

        _archive.CreateArchive("photos.zip", "photos", _folder.Path);
        _archive.ExtractArchive("photos.zip", "copy", _folder.Path);

        Assert.Equal("a.txt 1 bytes\n2026/b.txt 2 bytes\n2 files, 3 bytes", _archive.ListArchive("photos.zip", _folder.Path));
        Assert.Equal(["copy/2026/b.txt", "copy/a.txt", "photos.zip", "photos/2026/b.txt", "photos/a.txt"], _folder.Files);
        Assert.Equal("bb", File.ReadAllText(Path.Combine(_folder.Path, "copy", "2026", "b.txt")));
    }

    // an archive from anywhere: its entries are only names, and one bad name stops all of them
    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("..\\evil.txt")]
    [InlineData("sub/../../evil.txt")]
    [InlineData("../copy-2/evil.txt")]
    [InlineData("/evil.txt")]
    [InlineData("C:/evil.txt")]
    public void EntryThatLeadsOutOfTheTargetStopsTheWholeArchive(string entry)
    {
        Zip(("good.txt", "a"), (entry, "x"));

        Assert.Throws<InvalidDataException>(() => _archive.ExtractArchive("in.zip", "copy", _folder.Path));

        Assert.Equal(["in.zip"], _folder.Files);
    }

    [Theory]
    [InlineData("../copy")]
    [InlineData("C:/copy")]
    public void FolderOfTheCallNeverLeadsOutOfTheWorkingFolder(string folder)
    {
        Zip(("good.txt", "a"));

        Assert.Throws<ArgumentException>(() => _archive.ExtractArchive("in.zip", folder, _folder.Path));
        Assert.Throws<ArgumentException>(() => _archive.CreateArchive("out.zip", folder, _folder.Path));

        Assert.Equal(["in.zip"], _folder.Files);
    }

    [Fact]
    public void ArchiveNeverReplacesAFile()
    {
        var own = _folder.Write("copy/list.txt", "own");
        Zip(("new.txt", "a"), ("list.txt", "x"));

        Assert.Throws<IOException>(() => _archive.ExtractArchive("in.zip", "copy", _folder.Path));
        Assert.Throws<IOException>(() => _archive.CreateArchive("in.zip", "copy", _folder.Path));

        Assert.Equal("own", File.ReadAllText(own));
        Assert.Equal(["copy/list.txt", "in.zip"], _folder.Files);
    }

    [Fact]
    public void ArchiveThatUnpacksOverTheLimitIsRefused()
    {
        Zip(("a.txt", "a"), ("large.txt", new string('0', 1024 * 1024)));

        var error = Assert.ThrowsAny<IOException>(() => _archive.ExtractArchive("in.zip", "copy", _folder.Path, maxArchiveMegabytes: 1));

        Assert.Contains("1 MB", error.Message);
        Assert.Equal(["in.zip"], _folder.Files);
    }

    [Fact]
    public void ArchiveBrokenInTheMiddleTakesBackTheFilesThatCame()
    {
        Zip(("a.txt", "a"), ("broken.txt", new string('0', 1024)));
        BreakTheData("broken.txt");

        Assert.Throws<InvalidDataException>(() => _archive.ExtractArchive("in.zip", "copy", _folder.Path));

        Assert.Equal(["in.zip"], _folder.Files);
    }

    [Fact]
    public void ArchiveWithTooManyEntriesIsRefused()
    {
        Zip(("a.txt", "a"), ("b.txt", "b"), ("c.txt", "c"));

        Assert.Throws<IOException>(() => _archive.ExtractArchive("in.zip", "copy", _folder.Path, maxEntries: 2));

        Assert.Equal(["in.zip"], _folder.Files);
    }

    // half of an archive would look like a whole one
    [Fact]
    public void FileThatCannotBePackedLeavesNoArchive()
    {
        _folder.Write("photos/a.txt", "a");
        using var busy = new FileStream(_folder.Write("photos/b.txt", "b"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var error = Assert.ThrowsAny<IOException>(() => _archive.CreateArchive("photos.zip", "photos", _folder.Path));

        Assert.StartsWith("b.txt ", error.Message);
        Assert.Equal(["photos/a.txt", "photos/b.txt"], _folder.Files);
    }

    public void Dispose() => _folder.Dispose();

    private void Zip(params (string Name, string Content)[] entries)
    {
        using var zip = ZipFile.Open(Path.Combine(_folder.Path, "in.zip"), ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(content);
        }
    }

    // the compressed bytes of an entry come after its header: 30 bytes, the name and the extra field
    private void BreakTheData(string entry)
    {
        var path = Path.Combine(_folder.Path, "in.zip");
        var bytes = File.ReadAllBytes(path);
        var name = Encoding.UTF8.GetBytes(entry);
        var header = bytes.AsSpan().IndexOf(name) - 30;
        var data = header + 30 + name.Length + BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 28));
        bytes[data] = 0xFF;
        File.WriteAllBytes(path, bytes);
    }
}
