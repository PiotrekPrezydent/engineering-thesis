using Microsoft.Extensions.AI;

namespace Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns.Generation;

// creates the chat client of one model provider, the name is the one kept in the group settings;
// the endpoint is the address of a local model server, a cloud provider leaves it out
public interface IChatClientProvider
{
    string ProviderName { get; }

    // false for a provider that needs neither an api key nor a model name (the offline dev provider)
    bool RequiresCredentials => true;

    IChatClient Create(string apiKey, string modelName, Uri? endpoint);
}
