using Google.GenAI;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// gemini models through the google sdk, one client per plan generation; the cloud api needs no endpoint
public class GoogleChatClientProvider : IChatClientProvider
{
    public const string Name = "google";

    public string ProviderName => Name;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        return new Client(apiKey: apiKey).AsIChatClient(modelName);
    }
}
