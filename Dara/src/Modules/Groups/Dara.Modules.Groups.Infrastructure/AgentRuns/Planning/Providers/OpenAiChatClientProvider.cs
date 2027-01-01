// the library still marks its client of the responses api as one that may change
#pragma warning disable OPENAI001

using System.ClientModel;
using System.ClientModel.Primitives;
using Dara.BuildingBlocks.Infrastructure.Outbound;
using Dara.Contracts.Groups.Values;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Responses;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// openai and every server compatible with it (the endpoint of the configuration), one client per plan generation. The cloud
// takes tools together with reasoning only over its responses api, the compatible servers know the chat completions. An own
// server may need no key, the client still sends one
internal class OpenAiChatClientProvider : IChatClientProvider
{
    public const string Name = ModelProviderNames.OpenAi;

    // the client does not accept an empty key, a server without keys ignores this one
    private const string NoApiKey = "no-api-key";

    // a plan is a few kilobytes
    private const long MaxResponseBytes = 8 * 1024 * 1024;

    private readonly HttpClientPipelineTransport _endpointTransport;
    private readonly PipelineTransport? _cloudTransport;

    // one transport for the life of the process; the cloud keeps the one of the sdk, only a test gives another
    public OpenAiChatClientProvider(OutboundHttpHandlerFactory outbound, PipelineTransport? cloudTransport = null)
    {
        _cloudTransport = cloudTransport;
        _endpointTransport = new HttpClientPipelineTransport(new HttpClient(new ResponseLimitHandler(outbound.Create(), MaxResponseBytes))
        {
            Timeout = Timeout.InfiniteTimeSpan
        });
    }

    public string ProviderName => Name;

    public bool NeedsApiKey(bool hasEndpoint) => !hasEndpoint;

    public bool AcceptsEndpoint => true;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            throw new ArgumentException("the agent configuration has no model name", nameof(modelName));

        var credential = new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? NoApiKey : apiKey);

        // the time of a call is the limit of the plan generation; the sdk would stop a slow model after 100 s and ask it again
        var options = new OpenAIClientOptions { NetworkTimeout = Timeout.InfiniteTimeSpan };
        if (endpoint is null)
        {
            if (_cloudTransport is not null)
                options.Transport = _cloudTransport;

            return NotStored(new OpenAIClient(credential, options).GetResponsesClient().AsIChatClient(modelName));
        }

        // an account chose this address, so the outbound policy checks it
        options.Endpoint = endpoint;
        options.Transport = _endpointTransport;
        return new VerbatimCallsChatClient(new OpenAIClient(credential, options).GetChatClient(modelName).AsIChatClient());
    }

    // the cloud keeps every response unless told not to; the generator sends the whole conversation each time, so nobody needs them
    private static IChatClient NotStored(IChatClient client)
    {
        return client.AsBuilder()
            .ConfigureOptions(o => o.RawRepresentationFactory = _ => new CreateResponseOptions { StoredOutputEnabled = false })
            .Build();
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
