using System.ClientModel;
using System.Net.Sockets;
using Dara.BuildingBlocks.Application.Outbound;
using Google.GenAI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// what a group learns about a failed call of a model provider: one of four texts. The message of the exception can carry a
// part of the key or an answer of a server the account only guesses, so it goes neither to the group nor to the log
internal static class ProviderFailureReason
{
    private const string RefusedKey = "the model provider refused the api key";
    private const string RefusedLimits = "the model provider refused the request because of its limits";
    private const string Unreachable = "the model provider cannot be reached";
    private const string Other = "the model provider failed";

    public static string Of(Exception exception)
    {
        return StatusOf(exception) switch
        {
            401 or 403 => RefusedKey,
            429 => RefusedLimits,
            null when Chain(exception).Any(IsConnectionFailure) => Unreachable,
            _ => Other
        };
    }

    // the types and the status, safe for the log
    public static string Describe(Exception exception)
    {
        var types = string.Join(" > ", Chain(exception).Select(e => e is SocketException socket ? $"{e.GetType().Name} {socket.SocketErrorCode}" : e.GetType().Name));
        return StatusOf(exception) is { } status ? $"{types}, status {status}" : types;
    }

    // the status of an answer, null when there was none
    private static int? StatusOf(Exception exception)
    {
        return Chain(exception).Select(e => e switch
        {
            ClientResultException { Status: > 0 } openAi => openAi.Status,
            // gemini answers a wrong key with 400, like any other wrong request, and only the message tells them apart
            ApiException { StatusCode: 400 } google when google.Message.Contains("API key not valid", StringComparison.OrdinalIgnoreCase) => 401,
            ApiException { StatusCode: > 0 } google => google.StatusCode,
            HttpRequestException { StatusCode: { } status } => (int)status,
            _ => (int?)null
        }).FirstOrDefault(status => status is not null);
    }

    // a connection that takes too long ends with a cancellation nobody asked for
    private static bool IsConnectionFailure(Exception exception)
    {
        return exception is SocketException or HttpRequestException or OutboundAddressRefusedException or OperationCanceledException;
    }

    // the sdk of openai tries again and gives the failures of every try, the last one is enough
    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (var current = exception; current is not null;
             current = current is AggregateException { InnerExceptions: [.., var last] } ? last : current.InnerException)
        {
            yield return current;
        }
    }
}
