namespace Dara.Modules.Orchestration.Infrastructure.AgentRuns.Generation;

// the model providers this module supports; which one a group uses (provider, model, key) is data of the group, its
// defaults come from the seed, not from the host
public static class SupportedChatClientProviders
{
    public static IReadOnlyList<IChatClientProvider> All { get; } = [new GoogleChatClientProvider(), new DevChatClientProvider()];
}
