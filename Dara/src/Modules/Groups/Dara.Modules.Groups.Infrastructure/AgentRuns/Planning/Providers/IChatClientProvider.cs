using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// creates the chat client of one model provider, the name is the one kept in the agent configuration; the endpoint is the
// address of an own model server, a cloud provider leaves it out
internal interface IChatClientProvider
{
    string ProviderName { get; }

    // false for a provider that can work without an api key (servers compatible with openai)
    bool RequiresCredentials => true;

    // true for a provider that also reaches an own model server
    bool AcceptsEndpoint => false;

    IChatClient Create(string? apiKey, string modelName, Uri? endpoint);
}
