using System.Diagnostics.CodeAnalysis;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;

namespace Dara.Modules.Groups.Domain.AgentOwners;

// which model answers in the groups that chose it and with which key
public class AgentConfiguration : Entity
{
    public AgentConfigurationId Id { get; private set; }

    public string Name { get; private set; }

    public string ProviderName { get; private set; }

    public string ModelName { get; private set; }

    // null for a local model server and the dev provider
    public ApiKeyId? ApiKeyId { get; private set; }

    // the address of an own model server, null for a cloud provider, which knows its own
    public Uri? Endpoint { get; private set; }

    // added to the planning prompt of the server, never instead of it
    public string SystemPrompt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private AgentConfiguration() { }
#pragma warning restore CS8618

    private AgentConfiguration(string name, string providerName, string modelName, ApiKeyId? apiKeyId, Uri? endpoint, string? systemPrompt)
    {
        Id = new AgentConfigurationId(Guid.NewGuid());
        Change(name, providerName, modelName, apiKeyId, endpoint, systemPrompt);
    }

    // the owner has checked that the key is its own and fits the provider
    internal static AgentConfiguration Create(string name, string providerName, string modelName, ApiKeyId? apiKeyId, Uri? endpoint,
        string? systemPrompt)
    {
        return new AgentConfiguration(name, providerName, modelName, apiKeyId, endpoint, systemPrompt);
    }

    [MemberNotNull(nameof(Name), nameof(ProviderName), nameof(ModelName), nameof(SystemPrompt))]
    internal void Change(string name, string providerName, string modelName, ApiKeyId? apiKeyId, Uri? endpoint, string? systemPrompt)
    {
        CheckRule(new AgentSettingNameMustBeValidRule(name));
        CheckRule(new ModelProviderMustBeValidRule(providerName));
        CheckRule(new ModelNameMustBeValidRule(modelName));
        CheckRule(new EndpointMustBeAbsoluteHttpUriRule(endpoint));
        CheckRule(new SystemPromptMustNotBeTooLongRule(systemPrompt));

        Name = name.Trim();
        ProviderName = providerName.Trim();
        ModelName = modelName.Trim();
        ApiKeyId = apiKeyId;
        Endpoint = endpoint;
        SystemPrompt = systemPrompt?.Trim() ?? "";
    }
}
