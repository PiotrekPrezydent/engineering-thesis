namespace Dara.Plugins.Calendar.Guards;

// an error of a file with its short name only: the messages of the system name the whole path on this device, with the
// name of its user, and the message of an exception goes to the model
internal sealed class FileOperationException(string message) : IOException(message)
{
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);
    private const int FileExists = unchecked((int)0x80070050);
    private const int AlreadyExists = unchecked((int)0x800700B7);
    private const int DiskFull = unchecked((int)0x80070070);

    // runs an operation on the file or folder shown as name; an error that is short already goes on as it is
    public static T Guard<T>(string name, Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (Exception e) when (e is (IOException or UnauthorizedAccessException) and not FileOperationException)
        {
            throw new FileOperationException($"{name} {Reason(e)}");
        }
    }

    public static void Guard(string name, Action operation)
    {
        Guard(name, () =>
        {
            operation();
            return true;
        });
    }

    private static string Reason(Exception error)
    {
        return error switch
        {
            FileNotFoundException or DirectoryNotFoundException => "does not exist",
            UnauthorizedAccessException => "cannot be used, this device denies the access",
            PathTooLongException => "has a name too long for this device",
            _ => error.HResult switch
            {
                SharingViolation or LockViolation => "is in use by another program",
                FileExists or AlreadyExists => "already exists",
                DiskFull => "does not fit on the drive",
                _ => "cannot be read or written on this device",
            },
        };
    }
}
