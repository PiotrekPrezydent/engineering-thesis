using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// the types of file storage servers this module supports; the address, the key and the owner of a server are data of
// the module, the default server comes from the seed, not from the host
public static class SupportedFileStorage
{
    public static IReadOnlyList<IFileStorageHandler> Handlers { get; } =
    [
        new DaraStorageFileStorageHandler(new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
    ];
}
