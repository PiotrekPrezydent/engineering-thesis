namespace Dara.Modules.Plugins.Application.Files;

// the handlers the host gave, one per server type
public interface IFileStorageHandlers
{
    bool Supports(string serverTypeName);

    // UnknownFileStorageTypeException when no handler has the type
    IFileStorageHandler For(string serverTypeName);
}
