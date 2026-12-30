using Dara.Modules.Groups.Domain.AgentOwners.Events;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Domain.AgentOwners;

// an account with its keys of model providers and its agent configurations; it appears with the first of them, so accounts
// without an agent are not copied from identity
public class AgentOwner : Entity, IAggregateRoot
{
    public UserId Id { get; private set; }

    public IReadOnlyList<ApiKey> ApiKeys => _apiKeys.AsReadOnly();

    private List<ApiKey> _apiKeys;

    public IReadOnlyList<AgentConfiguration> Configurations => _configurations.AsReadOnly();

    private List<AgentConfiguration> _configurations;

    // ef core fills the properties
#pragma warning disable CS8618
    private AgentOwner() { }
#pragma warning restore CS8618

    private AgentOwner(UserId id)
    {
        Id = id;
        _apiKeys = [];
        _configurations = [];
    }

    public static AgentOwner Create(UserId userId)
    {
        return new AgentOwner(userId);
    }

    public ApiKey? FindApiKey(ApiKeyId apiKeyId)
    {
        return _apiKeys.FirstOrDefault(k => k.Id == apiKeyId);
    }

    public AgentConfiguration? FindConfiguration(AgentConfigurationId configurationId)
    {
        return _configurations.FirstOrDefault(c => c.Id == configurationId);
    }

    // what a run freezes, null when the configuration is gone
    public AgentConfigurationSnapshot? TakeSnapshot(AgentConfigurationId configurationId)
    {
        return FindConfiguration(configurationId) is { } c
            ? new AgentConfigurationSnapshot(Id, c.Id, c.ApiKeyId, c.ProviderName, c.ModelName, c.Endpoint, c.SystemPrompt)
            : null;
    }

    // the caller gives the id, because the encrypted key is bound to it
    public ApiKey AddApiKey(ApiKeyId id, string name, string providerName, EncryptedApiKey encryptedKey)
    {
        var apiKey = ApiKey.Create(id, name, providerName, encryptedKey);
        _apiKeys.Add(apiKey);
        return apiKey;
    }

    // null leaves the name or the key as it is; the provider never changes, configurations rely on it
    public void ChangeApiKey(ApiKeyId apiKeyId, string? name, EncryptedApiKey? encryptedKey)
    {
        var apiKey = GetApiKey(apiKeyId);

        if (name is not null)
            apiKey.Rename(name);

        if (encryptedKey is not null)
            apiKey.Replace(encryptedKey);
    }

    public void RemoveApiKey(ApiKeyId apiKeyId)
    {
        var apiKey = GetApiKey(apiKeyId);
        CheckRule(new ApiKeyInUseCannotBeRemovedRule(_configurations, apiKeyId));

        _apiKeys.Remove(apiKey);
    }

    public AgentConfiguration AddConfiguration(string name, string providerName, string modelName, ApiKeyId? apiKeyId, Uri? endpoint,
        string? systemPrompt)
    {
        CheckApiKey(apiKeyId, providerName);

        var configuration = AgentConfiguration.Create(name, providerName, modelName, apiKeyId, endpoint, systemPrompt);
        _configurations.Add(configuration);
        return configuration;
    }

    // the whole configuration; runs already started keep the one they froze
    public void ChangeConfiguration(AgentConfigurationId configurationId, string name, string providerName, string modelName,
        ApiKeyId? apiKeyId, Uri? endpoint, string? systemPrompt)
    {
        var configuration = GetConfiguration(configurationId);
        CheckApiKey(apiKeyId, providerName);

        configuration.Change(name, providerName, modelName, apiKeyId, endpoint, systemPrompt);
    }

    // groups that chose it lose their agent, each by its own command
    public void RemoveConfiguration(AgentConfigurationId configurationId)
    {
        _configurations.Remove(GetConfiguration(configurationId));

        AddDomainEvent(new AgentConfigurationRemovedDomainEvent(Id, configurationId));
    }

    private ApiKey GetApiKey(ApiKeyId apiKeyId)
    {
        var apiKey = FindApiKey(apiKeyId);
        CheckRule(new ApiKeyMustExistRule(apiKey));
        return apiKey!;
    }

    private AgentConfiguration GetConfiguration(AgentConfigurationId configurationId)
    {
        var configuration = FindConfiguration(configurationId);
        CheckRule(new AgentConfigurationMustExistRule(configuration));
        return configuration!;
    }

    private void CheckApiKey(ApiKeyId? apiKeyId, string providerName)
    {
        if (apiKeyId is null)
            return;

        CheckRule(new ModelProviderMustBeValidRule(providerName));
        CheckRule(new ApiKeyProviderMustMatchRule(GetApiKey(apiKeyId), providerName));
    }
}
