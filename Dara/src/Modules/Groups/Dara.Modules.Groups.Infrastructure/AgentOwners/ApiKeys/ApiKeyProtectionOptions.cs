namespace Dara.Modules.Groups.Infrastructure.AgentOwners.ApiKeys;

// from Modules:Groups:ApiKeyProtection; the key comes from the .env file only in development, elsewhere from a store of secrets
public record ApiKeyProtectionOptions
{
    // 32 bytes in base64, without it the module does not start
    public string Key { get; init; } = "";

    // written into every encrypted key, so a new key can replace the old one
    public int KeyVersion { get; init; } = 1;
}
