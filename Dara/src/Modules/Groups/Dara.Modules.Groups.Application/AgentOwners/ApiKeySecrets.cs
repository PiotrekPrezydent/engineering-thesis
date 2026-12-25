using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners;

// the plain key exists only in the command that adds it and right before a call of the model; the cipher text belongs to one
// key of one account
public static class ApiKeySecrets
{
    private const string Purpose = "groups.api-key";

    public static EncryptedApiKey ProtectApiKey(this ISecretProtector protector, UserId ownerId, ApiKeyId id, string apiKey)
    {
        return new EncryptedApiKey(protector.Protect(apiKey, ContextOf(ownerId, id)));
    }

    // a CryptographicException for a key it cannot read
    public static string UnprotectApiKey(this ISecretProtector protector, UserId ownerId, ApiKeyId id, EncryptedApiKey key)
    {
        return protector.Unprotect(key.CipherText, ContextOf(ownerId, id));
    }

    // the key encrypted again with the current key of the server; null when it already is or when nobody can read it any more
    public static EncryptedApiKey? RenewApiKey(this ISecretProtector protector, UserId ownerId, ApiKey apiKey)
    {
        try
        {
            return protector.IsOutdated(apiKey.EncryptedKey.CipherText)
                ? protector.ProtectApiKey(ownerId, apiKey.Id, protector.UnprotectApiKey(ownerId, apiKey.Id, apiKey.EncryptedKey))
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static SecretContext ContextOf(UserId ownerId, ApiKeyId id) => new(Purpose, ownerId.Value, id.Value);
}
