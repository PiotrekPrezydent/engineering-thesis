using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// the handlers the host gave to the composition root, by the type of the server
internal sealed class FileStorageHandlers : IFileStorageHandlers
{
    private readonly IReadOnlyDictionary<string, IFileStorageHandler> _handlers;

    public FileStorageHandlers(IEnumerable<IFileStorageHandler> handlers)
    {
        _handlers = handlers.ToDictionary(h => h.ServerTypeName, StringComparer.OrdinalIgnoreCase);
    }

    public bool Supports(string serverTypeName)
    {
        return _handlers.ContainsKey(serverTypeName);
    }

    public IFileStorageHandler For(string serverTypeName)
    {
        return _handlers.TryGetValue(serverTypeName, out var handler) ? handler : throw new UnknownFileStorageTypeException(serverTypeName);
    }
}
