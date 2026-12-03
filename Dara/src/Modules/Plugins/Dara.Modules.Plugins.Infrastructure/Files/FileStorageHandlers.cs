using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// the handlers the host gave to the composition root, by type name
public sealed class FileStorageHandlers : IFileStorageHandlers
{
    private readonly IReadOnlyDictionary<string, IFileStorageHandler> _handlers;

    public FileStorageHandlers(IEnumerable<IFileStorageHandler> handlers)
    {
        _handlers = handlers.ToDictionary(h => h.TypeName, StringComparer.OrdinalIgnoreCase);
    }

    public IFileStorageHandler For(string typeName)
    {
        return _handlers.TryGetValue(typeName, out var handler) ? handler : throw new UnknownFileStorageTypeException(typeName);
    }
}
