namespace Dara.Modules.Plugins.Application.Files;

// a file of the server is longer than Dara reads; the caller of a download learns only that there is no file now, a scan
// knows by the type that another try would not help
public class ServerFileTooLargeException : FileStorageUnavailableException
{
    public ServerFileTooLargeException(string serverName, long maxFileBytes) : base(serverName, $"file longer than {maxFileBytes} bytes")
    {
    }
}
