using Dara.Plugins.Files.Functions;

namespace Dara.Plugins.UnitTests;

public sealed class FilesTests : IDisposable
{
    private readonly WorkingFolder _folder = new();
    private readonly Files.Functions.Files _files = new();

    [Fact]
    public void FileGoesThroughItsWholeLife()
    {
        _files.CreateTextFile("list.txt", "żarówka", rootFolder: _folder.Path);
        _files.CreateTextFile("notes.md", "a", rootFolder: _folder.Path);

        Assert.Equal("żarówka", _files.ReadTextFile("list.txt", _folder.Path));
        Assert.Equal("list.txt, notes.md", _files.ListFiles(rootFolder: _folder.Path));
        Assert.True(_files.DeleteFile("list.txt", _folder.Path));
        Assert.False(_files.DeleteFile("list.txt", _folder.Path));
        Assert.Equal(["notes.md"], _folder.Files);
    }

    // the name comes from the model
    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("sub/../../secret.txt")]
    [InlineData("sub/list.txt")]
    [InlineData("..")]
    [InlineData("")]
    public void NameNeverLeadsOutOfTheWorkingFolder(string name)
    {
        var secret = Path.Combine(_folder.Around, "secret.txt");
        File.WriteAllText(secret, "secret");

        Assert.Throws<ArgumentException>(() => _files.ReadTextFile(name, _folder.Path));
        Assert.Throws<ArgumentException>(() => _files.DeleteFile(name, _folder.Path));
        Assert.Throws<ArgumentException>(() => _files.CreateTextFile(name, "x", overwrite: true, rootFolder: _folder.Path, allowedExtensions: "txt,"));

        Assert.Equal("secret", File.ReadAllText(secret));
        Assert.Equal(["../secret.txt"], _folder.Files);
    }

    [Fact]
    public void AbsolutePathIsRefusedAlsoInsideTheWorkingFolder()
    {
        var path = _folder.Write("list.txt", "a");

        Assert.Throws<ArgumentException>(() => _files.ReadTextFile(path, _folder.Path));
    }

    [Theory]
    [InlineData("../*")]
    [InlineData("..\\*")]
    public void PatternNeverLeadsOutOfTheWorkingFolder(string pattern)
    {
        Assert.Throws<ArgumentException>(() => _files.ListFiles(pattern, _folder.Path));
    }

    [Theory]
    [InlineData("run.bat")]
    [InlineData("run.txt.exe")]
    public void FileTheSystemWouldRunIsNotCreated(string name)
    {
        Assert.Throws<ArgumentException>(() => _files.CreateTextFile(name, "x", rootFolder: _folder.Path));

        Assert.Empty(_folder.Files);
    }

    [Fact]
    public void ExistingFileIsReplacedOnlyOnDemand()
    {
        var path = _folder.Write("list.txt", "old");

        Assert.ThrowsAny<IOException>(() => _files.CreateTextFile("list.txt", "new", rootFolder: _folder.Path));
        Assert.Equal("old", File.ReadAllText(path));

        _files.CreateTextFile("list.txt", "new", overwrite: true, rootFolder: _folder.Path);
        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void FileOverTheLimitIsNeitherWrittenNorRead()
    {
        var kilobyte = new string('a', 1024);
        _files.CreateTextFile("fits.txt", kilobyte, rootFolder: _folder.Path, maxFileKilobytes: 1);
        _folder.Write("large.txt", kilobyte + "a");

        Assert.Throws<IOException>(() => _files.CreateTextFile("more.txt", kilobyte + "a", rootFolder: _folder.Path, maxFileKilobytes: 1));
        Assert.Throws<IOException>(() => _files.ReadTextFile("large.txt", _folder.Path, maxFileKilobytes: 1));
        Assert.Equal(kilobyte, _files.ReadTextFile("fits.txt", _folder.Path, maxFileKilobytes: 1));
        Assert.DoesNotContain("more.txt", _folder.Files);
    }

    // the message of an exception goes to the model, the one of the system names the whole path
    [Fact]
    public void ErrorOfTheSystemComesWithoutThePathOnThisDevice()
    {
        using var busy = new FileStream(_folder.Write("list.txt", "a"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var error = Assert.ThrowsAny<IOException>(() => _files.ReadTextFile("list.txt", _folder.Path));

        Assert.StartsWith("list.txt ", error.Message);
        Assert.DoesNotContain(_folder.Around, error.ToString().Split(" at ")[0]);
    }

    [Fact]
    public void DeviceMayTurnDeletingOff()
    {
        _folder.Write("list.txt", "a");

        Assert.Throws<InvalidOperationException>(() => _files.DeleteFile("list.txt", _folder.Path, allowDelete: false));

        Assert.Equal(["list.txt"], _folder.Files);
    }

    public void Dispose() => _folder.Dispose();
}
