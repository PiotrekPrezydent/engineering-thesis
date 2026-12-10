using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// openai and every server compatible with it (the endpoint of the configuration), one client per plan generation; an own server
// may need no key, the client still sends one
public class OpenAiChatClientProvider : IChatClientProvider
{
    public const string Name = "openai";

    // the client does not accept an empty key, a server without keys ignores this one
    private const string NoApiKey = "no-api-key";

    public string ProviderName => Name;

    public bool RequiresCredentials => false;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            throw new ArgumentException("the agent configuration has no model name", nameof(modelName));

        var options = new OpenAIClientOptions();
        if (endpoint is not null)
            options.Endpoint = endpoint;

        var credential = new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? NoApiKey : apiKey);
        return new OpenAIClient(credential, options).GetChatClient(modelName).AsIChatClient();
    }
}
