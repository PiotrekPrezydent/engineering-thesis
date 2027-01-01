using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.IntegrationTests.Fakes;

// offline stand-in for a model: answers with the scripted rounds in order and keeps what it was sent
public class ScriptedPlanningChatClient : IChatClient
{
    public const long RoundInputTokens = 100;
    public const long RoundOutputTokens = 10;

    private readonly Queue<ScriptedRound> _rounds;
    private readonly List<ScriptedRequest> _requests = new();
    private readonly Lock _lock = new();
    private int _callCounter;

    public ScriptedPlanningChatClient(IEnumerable<ScriptedRound> rounds)
    {
        _rounds = new Queue<ScriptedRound>(rounds);
    }

    public IReadOnlyList<ScriptedRequest> Requests
    {
        get
        {
            lock (_lock)
                return _requests.ToList();
        }
    }

    public static ScriptedRound Calls(params (string Tool, string ArgumentsJson)[] calls)
    {
        return new ScriptedRound(calls, null, null);
    }

    // some providers give a call no id
    public static ScriptedRound CallsWithoutIds(params (string Tool, string ArgumentsJson)[] calls)
    {
        return Calls(calls) with { WithoutCallIds = true };
    }

    public static ScriptedRound Text(string text)
    {
        return new ScriptedRound([], text, null);
    }

    public static ScriptedRound Throws(Exception exception)
    {
        return new ScriptedRound([], null, exception);
    }

    // no answer and no exception, which no adapter of a provider should ever give
    public static ScriptedRound Nothing()
    {
        return new ScriptedRound([], null, null, IsMissing: true);
    }

    // the answer comes only after the gate opens, so a test can hold a generation in the middle
    public static ScriptedRound WaitsFor(Task gate, ScriptedRound then)
    {
        return then with { Gate = gate };
    }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ScriptedRound round;
        lock (_lock)
        {
            _requests.Add(new ScriptedRequest(messages.ToList(), options?.Tools?.ToList() ?? []));
            // a script needs no last text, a model with nothing left to say ends the plan; Requests tells how many rounds there were
            round = _rounds.Count > 0 ? _rounds.Dequeue() : Text("The plan is complete.");
        }

        if (round.Gate is not null)
            await round.Gate.WaitAsync(round.OnItsWay ? CancellationToken.None : cancellationToken);

        if (round.Exception is not null)
            throw round.Exception;

        if (round.IsMissing)
            return null!;

        var message = round.Text is not null
            ? new ChatMessage(ChatRole.Assistant, round.Text)
            : new ChatMessage(ChatRole.Assistant, round.Calls.Select(c => (AIContent)ToCall(c.Tool, c.ArgumentsJson, round.WithoutCallIds)).ToList());

        return new ChatResponse(message)
        {
            ModelId = "scripted",
            // every round costs the same, so a test can count the rounds in the usage of a run
            Usage = round.Usage ?? new UsageDetails { InputTokenCount = RoundInputTokens, OutputTokenCount = RoundOutputTokens },
            FinishReason = round.FinishReason ?? (round.Text is null ? ChatFinishReason.ToolCalls : ChatFinishReason.Stop)
        };
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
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

    // arguments as json elements, like the provider adapters give them; text that is no json object is a call without arguments
    // and with the error
    private FunctionCallContent ToCall(string tool, string argumentsJson, bool withoutId)
    {
        var id = withoutId ? "" : $"call_{Interlocked.Increment(ref _callCounter)}";

        return FunctionCallContent.CreateFromParsedArguments(argumentsJson, id, tool,
            json => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!.ToDictionary(a => a.Key, a => (object?)a.Value));
    }
}
