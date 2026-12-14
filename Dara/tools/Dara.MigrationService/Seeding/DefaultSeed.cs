using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Seeding;

// what every empty database gets, also without --seed: the account ServerAdmin and the default file storage server,
// which belongs to it. ServerAdmin is an ordinary account without special rights; as the owner of the server it reads
// the plugins on it and may remove them. The server is Dara.Storage.Api at Storage:DefaultServer:Url with its key
public static class DefaultSeed
{
    public const string StorageServerName = "Dara storage";

    // the handler of Dara.Storage.Api in Plugins
    public const string StorageServerType = "dara-storage";

    public static User Seed(SeedDatabase database, DefaultSeedSettings settings)
    {
        var serverAdmin = database.SeedUser(settings.ServerAdminLogin, settings.ServerAdminEmail, settings.ServerAdminPassword);
        database.SeedStorageServer(serverAdmin, StorageServerName, StorageServerType, settings.StorageUrl, settings.StorageAuthConfig,
            isDefault: true);
        return serverAdmin;
    }

    // a database with accounts gets no seed, only the address and the key of its default server follow the
    // configuration; "updated", "unchanged" or "missing"
    public static async Task<string> UpdateStorageServerAsync(PluginsContext context, DefaultSeedSettings settings,
        CancellationToken cancellationToken)
    {
        var server = await context.FileStorageServers.FirstOrDefaultAsync(s => s.IsDefault, cancellationToken);
        if (server is null)
            return "missing";

        // the domain keeps the address without the last slash
        if (server.Url == settings.StorageUrl.Trim().TrimEnd('/') && server.AuthConfig == settings.StorageAuthConfig)
            return "unchanged";

        server.ChangeConnection(settings.StorageUrl, settings.StorageAuthConfig);
        await context.SaveChangesAsync(cancellationToken);
        return "updated";
    }
}
