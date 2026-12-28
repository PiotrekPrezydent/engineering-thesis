using System.ClientModel;
using System.ClientModel.Primitives;
using Dara.BuildingBlocks.Infrastructure.Outbound;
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

    // a plan is a few kilobytes
    private const long MaxResponseBytes = 8 * 1024 * 1024;

    private readonly HttpClientPipelineTransport _endpointTransport;

    // one transport for the life of the process; the time of a call is the limit of the plan generation
    public OpenAiChatClientProvider(OutboundHttpHandlerFactory outbound)
    {
        _endpointTransport = new HttpClientPipelineTransport(new HttpClient(new ResponseLimitHandler(outbound.Create(), MaxResponseBytes))
        {
            Timeout = Timeout.InfiniteTimeSpan
        });
    }

    public string ProviderName => Name;

    public bool RequiresCredentials => false;

    public bool AcceptsEndpoint => true;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            throw new ArgumentException("the agent configuration has no model name", nameof(modelName));

        var options = new OpenAIClientOptions();
        if (endpoint is not null)
        {
            // an account chose this address, so the outbound policy checks it; the cloud api keeps the transport of the sdk
            options.Endpoint = endpoint;
            options.Transport = _endpointTransport;
        }

        var credential = new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? NoApiKey : apiKey);
        return new OpenAIClient(credential, options).GetChatClient(modelName).AsIChatClient();
    }
}
