using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.IntegrationTests.Fakes;

// stands in for the google provider, every plan generation gets the scripted client of the test
public class ScriptedChatClientProvider : IChatClientProvider
{
    private readonly Lock _lock = new();
    private readonly List<(string? ApiKey, string ModelName, Uri? Endpoint)> _clients = new();

    public ScriptedChatClientProvider(params ScriptedRound[] rounds)
    {
        Client = new ScriptedPlanningChatClient(rounds);
    }

    public string ProviderName => GoogleChatClientProvider.Name;

    // unlike the real one, so a test with one provider can also save an endpoint
    public bool AcceptsEndpoint => true;

    public ScriptedPlanningChatClient Client { get; }

    public IReadOnlyList<(string? ApiKey, string ModelName, Uri? Endpoint)> CreatedClients
    {
        get
        {
            lock (_lock)
                return _clients.ToList();
        }
    }

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        lock (_lock)
            _clients.Add((apiKey, modelName, endpoint));

        return Client;
    }
}
