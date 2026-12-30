namespace Dara.Modules.Plugins.Application.Files;

// the file storage server works but takes no file this large, so another try would not help; the api turns it into 413.
// The message goes to the caller, the server is in the inner exception for the log
public class FileTooLargeForStorageException : Exception
{
    public FileTooLargeForStorageException(string serverName)
        : base("The file is larger than the file storage server takes", new IOException($"File storage server '{serverName}': file too large"))
    {
    }
}
