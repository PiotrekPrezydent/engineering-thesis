namespace Dara.Clients.Sdk.UnitTests;

// a folder of its own for one test, removed after it
public sealed class TemporaryFolder : IDisposable
{
    public TemporaryFolder()
    {
        // right in the temp folder, a folder shared by the tests would stay after them
        Path = Directory.CreateTempSubdirectory("dara-sdk-tests-").FullName;
    }

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // a file still open in another test thread; the temp folder is cleaned by the system
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
