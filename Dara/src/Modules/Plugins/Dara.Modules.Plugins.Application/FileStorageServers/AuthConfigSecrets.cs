using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers;

// the plain credentials exist only in the command that saves them and right before a request to the server; the cipher text
// belongs to one server of one account
public static class AuthConfigSecrets
{
    private const string Purpose = "plugins.storage-server-auth-config";

    // null for a server without credentials; a broken rule for a text that is no json object
    public static EncryptedAuthConfig? ProtectAuthConfig(this ISecretProtector protector, UserId ownerId, FileStorageServerId id, string? authConfig)
    {
        return FileStorageServer.ReadAuthConfig(authConfig) is { } plain
            ? new EncryptedAuthConfig(protector.Protect(plain, ContextOf(ownerId, id)))
            : null;
    }

    // a json object, an empty one for a server without credentials; a CryptographicException for credentials it cannot read
    public static string UnprotectAuthConfig(this ISecretProtector protector, FileStorageServer server)
    {
        return server.EncryptedAuthConfig is { } authConfig
            ? protector.Unprotect(authConfig.CipherText, ContextOf(server.OwnerId, server.Id))
            : FileStorageServer.EmptyAuthConfig;
    }

    // encrypts the credentials again when they are not encrypted with the current key of the server; those nobody can read any
    // more stay as they are
    public static void RenewAuthConfig(this ISecretProtector protector, FileStorageServer server)
    {
        try
        {
            if (server.EncryptedAuthConfig is { } authConfig && protector.IsOutdated(authConfig.CipherText))
                server.RenewAuthConfig(protector.ProtectAuthConfig(server.OwnerId, server.Id, protector.UnprotectAuthConfig(server)));
        }
        catch (CryptographicException)
        {
        }
    }

    private static SecretContext ContextOf(UserId ownerId, FileStorageServerId id) => new(Purpose, ownerId.Value, id.Value);
}
