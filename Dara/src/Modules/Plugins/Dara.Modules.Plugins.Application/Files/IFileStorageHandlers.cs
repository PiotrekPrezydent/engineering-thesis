namespace Dara.Modules.Plugins.Application.Files;

// the handlers the host gave, one per type name
public interface IFileStorageHandlers
{
    // UnknownFileStorageTypeException when no handler has the type
    IFileStorageHandler For(string typeName);
}
