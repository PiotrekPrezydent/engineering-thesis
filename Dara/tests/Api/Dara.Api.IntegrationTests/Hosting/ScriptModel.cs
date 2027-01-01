using System.Runtime.CompilerServices;
using System.Text.Json;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Microsoft.Extensions.AI;

namespace Dara.Api.IntegrationTests.Hosting;

// a model that does what the prompt says: every line "<tool> <json arguments>" is the next call, the last line
// "answer: <text>" is the template of the answer
public sealed class ScriptModel : IChatClientProvider
{
    public const string Name = "script";
    private const string AnswerPrefix = "answer:";

    public string ProviderName => Name;

    public bool NeedsApiKey(bool hasEndpoint) => false;

    public bool AcceptsEndpoint => true;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint) => new Client();

    private sealed class Client : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var conversation = messages.ToList();
            // the prompt comes after the name of its author
            var prompt = conversation.Last(m => m.Role == ChatRole.User).Text;
            var lines = prompt[(prompt.IndexOf(" : ", StringComparison.Ordinal) + 3)..].Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var line = lines[conversation.Count(m => m.Role == ChatRole.Assistant && m.Contents.OfType<FunctionCallContent>().Any())];
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [Answer(line, options)])));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = await GetResponseAsync(messages, options, cancellationToken);
            foreach (var update in response.ToChatResponseUpdates())
                yield return update;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }

        private static AIContent Answer(string line, ChatOptions? options)
        {
            if (line.StartsWith(AnswerPrefix, StringComparison.Ordinal))
                return new TextContent(line[AnswerPrefix.Length..].Trim());

            var tool = line[..line.IndexOf(' ')];
            if (options?.Tools?.Any(t => t.Name == tool) != true)
                return new TextContent($"no tool {tool}");

            // arguments as json elements, like the real providers give them
            var arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(line[tool.Length..])!
                .ToDictionary(a => a.Key, a => (object?)a.Value);
            return new FunctionCallContent($"call-{Guid.NewGuid():N}", tool, arguments);
        }
    }
}
