using Dara.Contracts.Groups.Values;
using Google.GenAI;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// gemini models through the google sdk, one client per plan generation; an endpoint left in an old configuration is not used
internal class GoogleChatClientProvider : IChatClientProvider
{
    public const string Name = ModelProviderNames.Google;

    public string ProviderName => Name;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        var client = new Client(apiKey: apiKey);
        return new OwningChatClient(client.AsIChatClient(modelName), client);
    }

    // the adapter of the google sdk leaves its client open when it is disposed, so the client is closed with it here
    private sealed class OwningChatClient : DelegatingChatClient
    {
        private readonly Client _client;

        public OwningChatClient(IChatClient adapter, Client client) : base(adapter)
        {
            _client = client;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _client.Dispose();

            base.Dispose(disposing);
        }
    }
}
