using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Dara.Modules.Plugins.Application.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Secrets;

// after the migrations every saved secret gets the current format and the current key: a sql migration does not know the key.
// A second run finds nothing to do. A secret nobody can read stays as it is and is only reported, its owner enters it again
public sealed class SecretUpdate
{
    private readonly SecretKeyRing _keys;
    private readonly ISecretProtector _protector;
    private readonly ILogger _logger;

    public SecretUpdate(SecretKeyRing keys, ISecretProtector protector, ILogger logger)
    {
        _keys = keys;
        _protector = protector;
        _logger = logger;
    }

    // the number of api keys encrypted again
    public async Task<int> UpdateApiKeysAsync(GroupsContext context, CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var owner in await context.AgentOwners.Include(o => o.ApiKeys).ToListAsync(cancellationToken))
        {
            foreach (var apiKey in owner.ApiKeys)
            {
                try
                {
                    if (Read(owner, apiKey) is not { } plain)
                        continue;

                    owner.ChangeApiKey(apiKey.Id, null, _protector.ProtectApiKey(owner.Id, apiKey.Id, plain));
                    updated++;
                }
                catch (CryptographicException exception)
                {
                    _logger.LogWarning("The api key {ApiKeyId} of the account {UserId} cannot be read, it must be entered again: {Reason}",
                        apiKey.Id.Value, owner.Id.Value, exception.Message);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        return updated;
    }

    // the number of servers, also removed ones, whose credentials were encrypted now; before EncryptStorageServerAuthConfig they
    // were plain json objects
    public async Task<int> UpdateStorageServersAsync(PluginsContext context, CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var server in await context.FileStorageServers.ToListAsync(cancellationToken))
        {
            if (server.EncryptedAuthConfig is not { CipherText: var text })
                continue;

            try
            {
                var isPlain = text.StartsWith('{');
                var authConfig = isPlain ? text : _protector.UnprotectAuthConfig(server);
                if (!isPlain && !_protector.IsOutdated(text))
                    continue;

                server.RenewAuthConfig(_protector.ProtectAuthConfig(server.OwnerId, server.Id, authConfig));
                updated++;
            }
            catch (CryptographicException exception)
            {
                _logger.LogWarning("The credentials of the file storage server {ServerId} cannot be read, they must be entered again: {Reason}",
                    server.Id.Value, exception.Message);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        return updated;
    }

    // null for a key that is up to date
    private string? Read(AgentOwner owner, ApiKey apiKey)
    {
        var cipherText = apiKey.EncryptedKey.CipherText;
        if (UnboundApiKeys.IsUnbound(cipherText))
            return UnboundApiKeys.Unprotect(cipherText, _keys);

        // an up to date key is opened too, so one of another server key is reported here and not at its first use
        var plain = _protector.UnprotectApiKey(owner.Id, apiKey.Id, apiKey.EncryptedKey);
        return _protector.IsOutdated(cipherText) ? plain : null;
    }
}
