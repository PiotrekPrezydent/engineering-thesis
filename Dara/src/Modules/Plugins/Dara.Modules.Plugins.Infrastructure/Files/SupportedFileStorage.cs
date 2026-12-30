using Dara.BuildingBlocks.Infrastructure.Outbound;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// the types of file storage servers this module supports; the address, the key and the owner of a server are data of
// the module, the default server comes from the seed, not from the host. An account chooses the address, so every connection
// goes through the outbound policy
internal static class SupportedFileStorage
{
    // a list of files is read whole into the memory
    private const long MaxListBytes = 4 * 1024 * 1024;

    public static IReadOnlyList<IFileStorageHandler> Create(OutboundHttpHandlerFactory outbound)
    {
        return
        [
            new DaraStorageFileStorageHandler(new HttpClient(outbound.Create())
            {
                Timeout = TimeSpan.FromSeconds(30),
                MaxResponseContentBufferSize = MaxListBytes
            })
        ];
    }
}
