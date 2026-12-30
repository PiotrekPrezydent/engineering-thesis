using System.Diagnostics.CodeAnalysis;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;

namespace Dara.Modules.Groups.Domain.AgentOwners;

// a key of one model provider, it never goes back out of the server
public class ApiKey : Entity
{
    public ApiKeyId Id { get; private set; }

    public string Name { get; private set; }

    // configurations of another provider cannot use the key
    public string ProviderName { get; private set; }

    public EncryptedApiKey EncryptedKey { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private ApiKey() { }
#pragma warning restore CS8618

    private ApiKey(ApiKeyId id, string name, string providerName, EncryptedApiKey encryptedKey)
    {
        CheckRule(new ModelProviderMustBeValidRule(providerName));

        Id = id;
        ProviderName = providerName.Trim();
        EncryptedKey = encryptedKey;
        Rename(name);
    }

    internal static ApiKey Create(ApiKeyId id, string name, string providerName, EncryptedApiKey encryptedKey)
    {
        return new ApiKey(id, name, providerName, encryptedKey);
    }

    [MemberNotNull(nameof(Name))]
    internal void Rename(string name)
    {
        CheckRule(new AgentSettingNameMustBeValidRule(name));

        Name = name.Trim();
    }

    internal void Replace(EncryptedApiKey encryptedKey)
    {
        EncryptedKey = encryptedKey;
    }
}
