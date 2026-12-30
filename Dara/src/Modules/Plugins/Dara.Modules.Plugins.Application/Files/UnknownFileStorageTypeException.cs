namespace Dara.Modules.Plugins.Application.Files;

// no handler of the host knows the type: a wrong type of a new server, which the api turns into 400, or a server in the
// database whose handler is gone
public class UnknownFileStorageTypeException : Exception
{
    public UnknownFileStorageTypeException(string serverTypeName)
        : base($"No file storage handler for the server type '{serverTypeName}'")
    {
        ServerTypeName = serverTypeName;
    }

    public string ServerTypeName { get; }
}
