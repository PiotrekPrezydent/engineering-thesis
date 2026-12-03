namespace Dara.Modules.Plugins.Application.Files;

// the file storage server did not answer or answered with an error, the api turns it into 503
public class FileStorageUnavailableException : Exception
{
    public FileStorageUnavailableException(string serverName, string message, Exception? innerException = null)
        : base($"File storage server '{serverName}' is unavailable: {message}", innerException)
    {
        ServerName = serverName;
    }

    public string ServerName { get; }
}
