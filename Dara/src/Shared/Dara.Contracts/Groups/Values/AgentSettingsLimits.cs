namespace Dara.Contracts.Groups.Values;

// of the api keys and the agent configurations of an account, counted after trim; a longer value is 400
public static class AgentSettingsLimits
{
    public const int MaxNameLength = 100;
    public const int MaxProviderNameLength = 50;
    public const int MaxModelNameLength = 200;
    public const int MaxSystemPromptLength = 4000;
}
