using System.Diagnostics;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// a stored message keeps the trace of the request it comes from and its handling goes on in that trace, so the trace id of
// a refused request or of a parked message finds everything that followed from the request in the logs of every module
public static class MessageTrace
{
    // traceparent of W3C trace context
    public const int MaxLength = 55;

    // null for work nobody asked for, like a cleaning
    public static string? Current => Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity ? activity.Id : null;

    // the current activity until it is disposed; without a stored trace it starts a new one
    public static Activity Continue(string messageType, string? traceParent)
    {
        var activity = new Activity(messageType);
        if (traceParent is not null)
            activity.SetParentId(traceParent);

        return activity.Start();
    }
}
