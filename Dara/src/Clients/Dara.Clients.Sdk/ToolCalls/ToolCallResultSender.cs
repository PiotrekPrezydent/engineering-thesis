using System.Net;
using System.Text;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Contracts.Errors;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Values;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.ToolCalls;

// the answer to a tool call over http: the result within ToolCallResultLimits or a rejection with its reason. Both are
// sent again after a failure of the network or of the server (5xx) and after a refusal for now (408, 429 after its
// Retry-After, 409 concurrency_conflict), up to 20 tries with growing pauses; a final refusal (400, 403, 404 a call of
// another client or an unknown one, 409 tool_call_not_awaiting: the call ended by a timeout, a cancel or a second answer)
// ends at once, and so does a 401, but its call still waits for an answer. Answers do not outlive a restart of the client
internal sealed class ToolCallResultSender
{
    private const int MaxAttempts = 20;

    private static readonly TimeSpan[] Pauses =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    private static readonly TimeSpan LongestPause = TimeSpan.FromMinutes(1);

    private readonly DaraApi _api;
    private readonly Action<DaraClientEvent> _raise;
    private readonly ILogger _logger;
    private readonly CancellationToken _stop;

    public ToolCallResultSender(DaraApi api, Action<DaraClientEvent> raise, ILogger logger, CancellationToken stop)
    {
        _api = api;
        _raise = raise;
        _logger = logger;
        _stop = stop;
    }

    // the server takes at most ToolCallResultLimits: a longer error is cut, a longer result is a failure
    public static ReportToolCallResultRequest Limit(FunctionOutcome outcome)
    {
        if (outcome.Succeeded)
        {
            var length = outcome.ResultJson is null ? 0 : Encoding.UTF8.GetByteCount(outcome.ResultJson);
            return length <= ToolCallResultLimits.MaxResultJsonLength
                ? new ReportToolCallResultRequest(true, outcome.ResultJson, null)
                : new ReportToolCallResultRequest(false, null,
                    $"the result has {length} bytes of json, more than {ToolCallResultLimits.MaxResultJsonLength}");
        }

        var error = string.IsNullOrWhiteSpace(outcome.Error) ? "the function failed" : outcome.Error;
        return new ReportToolCallResultRequest(false, null,
            error.Length > ToolCallResultLimits.MaxErrorLength ? error[..ToolCallResultLimits.MaxErrorLength] : error);
    }

    // true when the server has the answer or takes none any more; false when the call still waits there for one
    public Task<bool> ReportAsync(Guid toolCallId, ReportToolCallResultRequest result)
    {
        return SendAsync(toolCallId, () => _api.ToolCalls.ReportResultAsync(toolCallId, result, _stop));
    }

    public Task<bool> RejectAsync(Guid toolCallId, string reason)
    {
        return SendAsync(toolCallId, () => _api.ToolCalls.RejectAsync(toolCallId, reason, _stop));
    }

    private async Task<bool> SendAsync(Guid toolCallId, Func<Task> send)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var pause = Pauses[Math.Min(attempt, Pauses.Length - 1)];
            try
            {
                await send();
                return true;
            }
            catch (DaraApiException e) when (!RetryPolicy.IsTransient(e))
            {
                _logger.LogWarning("The answer to tool call {ToolCallId} was refused: {Message}", toolCallId, e.Message);
                _raise(new ToolCallResultNotDelivered(toolCallId,
                    e.Is(GroupsErrorCodes.ToolCallNotAwaiting) ? $"the call takes no answer any more: {e.Message}" : e.Message));
                // without a session the server took nothing
                return e.StatusCode != HttpStatusCode.Unauthorized;
            }
            catch (Exception e) when (e is DaraApiException or HttpRequestException or TaskCanceledException && !_stop.IsCancellationRequested)
            {
                _logger.LogWarning("The answer to tool call {ToolCallId} could not be sent ({Message}), trying again", toolCallId, e.Message);
                if (e is DaraApiException { RetryAfter: { } retryAfter } && retryAfter > pause)
                    pause = retryAfter < LongestPause ? retryAfter : LongestPause;
            }
            catch (OperationCanceledException)
            {
                return false;
            }

            try
            {
                await Task.Delay(pause, _stop);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        _raise(new ToolCallResultNotDelivered(toolCallId, $"the server did not take the answer in {MaxAttempts} attempts"));
        return false;
    }
}
