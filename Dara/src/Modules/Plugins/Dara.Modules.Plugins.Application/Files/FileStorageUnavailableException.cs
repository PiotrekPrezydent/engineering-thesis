namespace Dara.Modules.Plugins.Application.Files;

// the file storage server did not answer or answered with an error, the api turns it into 503. The message is always the
// same, because it goes to the caller; what happened (a refused connection, a status) is in the inner exception for the log
public class FileStorageUnavailableException : Exception
{
    public FileStorageUnavailableException(string serverName, string detail, Exception? cause = null)
        : base("The file storage server is unavailable", new IOException($"File storage server '{serverName}': {detail}", cause))
    {
        ServerName = serverName;
    }

    public string ServerName { get; }
}
