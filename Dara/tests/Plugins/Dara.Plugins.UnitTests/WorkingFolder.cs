namespace Dara.Plugins.UnitTests;

// the working folder of a plugin inside a folder of one test, so a file that got out of it is seen; removed after the test
public sealed class WorkingFolder : IDisposable
{
    private readonly DirectoryInfo _test = Directory.CreateTempSubdirectory("dara-plugin-tests-");

    public WorkingFolder()
    {
        Path = Directory.CreateDirectory(System.IO.Path.Combine(_test.FullName, "work")).FullName;
    }

    public string Path { get; }

    public string Around => _test.FullName;

    // every file of the test by its path from the working folder, with /
    public IReadOnlyList<string> Files => Directory.EnumerateFiles(_test.FullName, "*", SearchOption.AllDirectories)
        .Select(file => System.IO.Path.GetRelativePath(Path, file).Replace('\\', '/'))
        .Order(StringComparer.Ordinal)
        .ToList();

    public string Write(string name, string content)
    {
        var path = System.IO.Path.Combine(Path, name);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose() => _test.Delete(recursive: true);
}
