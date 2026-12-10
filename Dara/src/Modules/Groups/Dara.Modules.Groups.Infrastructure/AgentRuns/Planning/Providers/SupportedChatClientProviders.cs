namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// the model providers this module supports; which one a group uses (provider, model, key) is data of the agent configuration
public static class SupportedChatClientProviders
{
    public static IReadOnlyList<IChatClientProvider> All { get; } =
        [new GoogleChatClientProvider(), new OpenAiChatClientProvider(), new DevChatClientProvider()];
}
