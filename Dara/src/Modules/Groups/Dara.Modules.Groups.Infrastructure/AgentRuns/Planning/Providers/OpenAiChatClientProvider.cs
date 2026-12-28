using System.ClientModel;
using System.ClientModel.Primitives;
using Dara.BuildingBlocks.Infrastructure.Outbound;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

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
        return new VerbatimCallsChatClient(new OpenAIClient(credential, options).GetChatClient(modelName).AsIChatClient());
    }

    // the adapter builds the message with the calls of the model anew and loses the fields it does not know. Gemini puts the
    // signature of its thought there and refuses the next request without it, so the message goes back as the server sent it
    private sealed class VerbatimCallsChatClient : DelegatingChatClient
    {
        public VerbatimCallsChatClient(IChatClient adapter) : base(adapter)
        {
        }

        public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken);
            // a call without an id gets one from the generator, and only the rebuilt message carries it
            if (response.RawRepresentation is ChatCompletion { ToolCalls.Count: > 0 } completion && completion.ToolCalls.All(c => !string.IsNullOrEmpty(c.Id)))
                response.Messages[^1].RawRepresentation = new AssistantChatMessage(completion);

            return response;
        }
    }
}
