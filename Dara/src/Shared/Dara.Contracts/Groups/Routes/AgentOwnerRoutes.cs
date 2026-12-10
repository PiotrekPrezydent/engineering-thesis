using Dara.Contracts.Identity.Routes;

namespace Dara.Contracts.Groups.Routes;

// the api keys, the agent configurations and the token usage of an account
public static class AgentOwnerRoutes
{
    public const string Prefix = UserRoutes.Prefix;

    public const string ApiKeysTemplate = UserRoutes.UserTemplate + "/agent-api-keys";
    public static string ApiKeys(Guid userId) => $"{UserRoutes.User(userId)}/agent-api-keys";

    public const string ApiKeyTemplate = ApiKeysTemplate + "/{apiKeyId:guid}";
    public static string ApiKey(Guid userId, Guid apiKeyId) => $"{ApiKeys(userId)}/{apiKeyId}";

    public const string AgentConfigurationsTemplate = UserRoutes.UserTemplate + "/agent-configurations";
    public static string AgentConfigurations(Guid userId) => $"{UserRoutes.User(userId)}/agent-configurations";

    public const string AgentConfigurationTemplate = AgentConfigurationsTemplate + "/{configurationId:guid}";
    public static string AgentConfiguration(Guid userId, Guid configurationId) =>
        $"{AgentConfigurations(userId)}/{configurationId}";

    public const string AgentUsageTemplate = UserRoutes.UserTemplate + "/agent-usage";
    public static string AgentUsage(Guid userId) => $"{UserRoutes.User(userId)}/agent-usage";
}
