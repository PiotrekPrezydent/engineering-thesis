using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.BuildingBlocks.Domain.Rules;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;

namespace Dara.Modules.Groups.Application.AgentOwners;

// the plain key exists only in the command that adds it and right before a call of the model; the cipher text belongs to one
// key of one account
public static class ApiKeySecrets
{
    private const string Purpose = "groups.api-key";

    // a key the account gives; a space or a new line around it comes from copying
    public static EncryptedApiKey ProtectApiKey(this ISecretProtector protector, UserId ownerId, ApiKeyId id, string apiKey)
    {
        BusinessRules.Check(new PlainApiKeyMustBeValidRule(apiKey));
        return protector.Encrypt(ownerId, id, apiKey.Trim());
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
                ? protector.Encrypt(ownerId, apiKey.Id, protector.UnprotectApiKey(ownerId, apiKey.Id, apiKey.EncryptedKey))
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static EncryptedApiKey Encrypt(this ISecretProtector protector, UserId ownerId, ApiKeyId id, string apiKey)
    {
        return new EncryptedApiKey(protector.Protect(apiKey, ContextOf(ownerId, id)));
    }

    private static SecretContext ContextOf(UserId ownerId, ApiKeyId id) => new(Purpose, ownerId.Value, id.Value);
}
