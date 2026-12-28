using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Web.Components.Groups;

// the question before a run is cancelled; the server only tells the device to stop, it does not know whether it did
public static class CancelRunText
{
    public static string Question(string status)
    {
        return status == AgentRunStatuses.Executing
            ? "Cancel this run? The device is told to stop the step it runs now. A function that cannot be interrupted, or a device that is "
              + "offline, still finishes it, but the result is not used."
            : "Cancel this run?";
    }
}
