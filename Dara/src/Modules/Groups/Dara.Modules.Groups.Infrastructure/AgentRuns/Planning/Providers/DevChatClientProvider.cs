using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

// development only: a model without network or key. A prompt "<tool> <json object>" becomes one call of that tool, anything
// else is answered with the expected form as text
public class DevChatClientProvider : IChatClientProvider
{
    public const string Name = "dev";

    public const string DoneText = "The plan is ready.";

    public string ProviderName => Name;

    public bool RequiresCredentials => false;

    public IChatClient Create(string? apiKey, string modelName, Uri? endpoint)
    {
        return new DevChatClient();
    }

    private sealed class DevChatClient : IChatClient
    {
        // the generator puts "<author> : <prompt>" in the user message
        private const string AuthorSeparator = " : ";

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();

            // the call came back (with a result or an error), the generator judges it
            if (list.Any(m => m.Contents.OfType<FunctionResultContent>().Any()))
                return Task.FromResult(Answer(DoneText));

            var tools = (options?.Tools ?? []).OfType<AIFunctionDeclaration>().Select(t => t.Name).ToList();
            var prompt = PromptOf(list);
            var separator = prompt.IndexOfAny([' ', '\t', '\r', '\n']);
            var alias = separator < 0 ? prompt : prompt[..separator];
            var tool = tools.FirstOrDefault(t => string.Equals(t, alias, StringComparison.OrdinalIgnoreCase));
            if (tool is null)
                return Task.FromResult(Answer(Expected(tools)));

            var json = separator < 0 ? "" : prompt[separator..].Trim();
            if (!TryArguments(json.Length == 0 ? "{}" : json, out var arguments))
                return Task.FromResult(Answer($"The arguments of {tool} must be one json object. {Expected(tools)}"));

            var call = new FunctionCallContent("dev_call_1", tool, arguments);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [call]))
            {
                ModelId = Name,
                FinishReason = ChatFinishReason.ToolCalls
            });
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = await GetResponseAsync(messages, options, cancellationToken);
            foreach (var update in response.ToChatResponseUpdates())
                yield return update;
        }

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
        }

        public void Dispose()
        {
        }

        private static ChatResponse Answer(string text)
        {
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
            {
                ModelId = Name,
                FinishReason = ChatFinishReason.Stop
            };
        }

        private static string Expected(IReadOnlyList<string> tools)
        {
            return $"The dev model understands only the prompt \"<tool> <json arguments>\", for example \"{tools.FirstOrDefault() ?? "Tool"} {{}}\". Tools: {string.Join(", ", tools)}.";
        }

        private static string PromptOf(List<ChatMessage> messages)
        {
            var text = messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text.Trim() ?? "";
            var author = text.IndexOf(AuthorSeparator, StringComparison.Ordinal);
            return author < 0 ? text : text[(author + AuthorSeparator.Length)..].Trim();
        }

        // arguments as json elements, like the provider adapters give them
        private static bool TryArguments(string json, out Dictionary<string, object?> arguments)
        {
            arguments = [];
            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    return false;

                foreach (var property in document.RootElement.EnumerateObject())
                    arguments[property.Name] = property.Value.Clone();

                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
