using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Seeding;

// the file storage server new plugin collections use: inserted on every run when it is missing, also
// when the accounts are already there; its address, key and owner follow Storage:DefaultServer:Url, :ApiKey and
// :OwnerLogin (a login of DevelopmentData) of appsettings.json of this program, by default the local
// Dara.Storage.Api of its launch profile and, only in Development, its development key
public static class DefaultFileStorageServer
{
    // the migration StorageServers fills older rows with the same id
    public static readonly FileStorageServerId Id = new(Guid.Parse("5d0a4c3e-6b1f-4e64-9a1d-0064f11e5e01"));

    public const string DefaultUrl = "http://localhost:5290/dara-plugins";

    // the key of appsettings.Development.json of Dara.Storage.Api
    public const string DevelopmentApiKey = "dara-dev-storage-key";

    // "inserted", "updated" or "unchanged"; another default server added by hand is left as it is
    public static async Task<string> EnsureAsync(PluginsContext context, IConfiguration configuration, bool isDevelopment,
        CancellationToken cancellationToken)
    {
        var url = configuration["Storage:DefaultServer:Url"] is { Length: > 0 } configured ? configured : DefaultUrl;
        var apiKey = configuration["Storage:DefaultServer:ApiKey"] is { Length: > 0 } key ? key : isDevelopment ? DevelopmentApiKey : null;
        if (apiKey is null)
        {
            throw new InvalidOperationException("No Storage:DefaultServer:ApiKey outside Development: set Storage__DefaultServer__ApiKey to a key of Storage:ApiKeys of Dara.Storage.Api");
        }

        // the accounts have fixed ids, so the owner is known before they are inserted
        var ownerLogin = configuration["Storage:DefaultServer:OwnerLogin"];
        var owner = string.IsNullOrEmpty(ownerLogin)
            ? null
            : new UserId(DevelopmentData.Accounts.FirstOrDefault(a => a.Login == ownerLogin)?.UserId
                ?? throw new InvalidOperationException($"Storage:DefaultServer:OwnerLogin {ownerLogin} is not an account of DevelopmentData"));

        var authConfig = System.Text.Json.JsonSerializer.Serialize(new { apiKey });
        var server = await context.FileStorageServers.FirstOrDefaultAsync(s => s.Id == Id, cancellationToken);
        string result;
        if (server is null)
        {
            if (await context.FileStorageServers.AnyAsync(s => s.IsDefault, cancellationToken))
            {
                return "unchanged";
            }

            context.FileStorageServers.Add(FileStorageServer.Create("Dara storage", "dara-storage", url, authConfig, isDefault: true, Id, owner));
            result = "inserted";
        }
        else if (server.Url != url.TrimEnd('/') || server.AuthConfig != authConfig)
        {
            server.ChangeConnection(url, authConfig);
            result = "updated";
        }
        else
        {
            return "unchanged";
        }

        await context.SaveChangesAsync(cancellationToken);
        return result;
    }
}
