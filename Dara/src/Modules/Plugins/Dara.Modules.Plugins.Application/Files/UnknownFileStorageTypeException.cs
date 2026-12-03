namespace Dara.Modules.Plugins.Application.Files;

// a server in the database whose type no handler of the host knows, a configuration error
public class UnknownFileStorageTypeException : Exception
{
    public UnknownFileStorageTypeException(string typeName)
        : base($"No file storage handler for the server type '{typeName}'")
    {
        TypeName = typeName;
    }

    public string TypeName { get; }
}
