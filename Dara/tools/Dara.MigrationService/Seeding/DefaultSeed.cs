using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Plugins.Application.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Seeding;

// what every empty database gets, also without --seed: the account ServerAdmin and the default file storage server,
// which belongs to it. ServerAdmin is an ordinary account without special rights; as the owner of the server it reads
// the plugins on it and may remove them. The server is Dara.Storage.Api with its key, at Storage:DefaultServer:Url or,
// without this setting, on this computer
public static class DefaultSeed
{
    public const string StorageServerName = "Dara storage";

    // Urls of Dara.Storage.Api
    public const string LocalStorageUrl = "http://localhost:5290/dara-plugins";

    public static User Seed(SeedDatabase database, DefaultSeedSettings settings)
    {
        var account = settings.ServerAdmin ?? throw new InvalidOperationException("an empty database needs the settings of ServerAdmin");
        var serverAdmin = database.SeedUser(account.Login, account.Email, account.Password);
        database.SeedDefaultStorageServer(serverAdmin, StorageServerName, DaraStorageFileStorageHandler.TypeName,
            settings.StorageUrl ?? LocalStorageUrl, settings.StorageAuthConfig);
        return serverAdmin;
    }

    // false also when the database or its tables are not there yet
    public static async Task<bool> HasAccountsAsync(IdentityContext context, CancellationToken cancellationToken)
    {
        return await context.Database.CanConnectAsync(cancellationToken)
            && (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any()
            && await context.Users.AnyAsync(cancellationToken);
    }

    // a database with accounts gets no seed, only the address and the key of its default server follow the
    // configuration; "updated", "unchanged" or "missing". Without an address in the configuration a server its owner
    // moved elsewhere keeps its address and its key
    public static async Task<string> UpdateStorageServerAsync(PluginsContext context, DefaultSeedSettings settings,
        ISecretProtector protector, CancellationToken cancellationToken)
    {
        var server = await context.FileStorageServers.FirstOrDefaultAsync(s => s.IsDefault, cancellationToken);
        if (server is null)
            return "missing";

        // the domain keeps the address without the last slash
        var url = (settings.StorageUrl ?? LocalStorageUrl).Trim().TrimEnd('/');
        var movedByItsOwner = settings.StorageUrl is null && server.Url != url;
        if (movedByItsOwner || (server.Url == url && HasAuthConfig(server, settings.StorageAuthConfig, protector)))
            return "unchanged";

        server.ChangeConnection(url, protector.ProtectAuthConfig(server.OwnerId, server.Id, settings.StorageAuthConfig));
        await context.SaveChangesAsync(cancellationToken);
        return "updated";
    }

    // credentials nobody can read any more are replaced by the ones of the configuration
    private static bool HasAuthConfig(FileStorageServer server, string authConfig, ISecretProtector protector)
    {
        try
        {
            return protector.UnprotectAuthConfig(server) == authConfig;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
