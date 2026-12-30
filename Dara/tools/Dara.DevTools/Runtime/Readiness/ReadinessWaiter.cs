using System.Diagnostics;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Runtime.Readiness;

// asks a starting service for its state every second until it is ready, its process ends or the time is up, and says
// what it waits for
public static class ReadinessWaiter
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SayEvery = TimeSpan.FromSeconds(15);

    // the last state; Stopped when the process ended, Unknown when the time is up
    public static async Task<HealthState> WaitAsync(IPart part, PartContext context, PartProcess process, TimeSpan timeout)
    {
        var address = part.Address(context);
        context.Say($"{part.Name}: waiting until {(address is null ? "it is ready" : $"{address} answers")} (up to {timeout.TotalSeconds:0} s)");
        var watch = Stopwatch.StartNew();
        var said = TimeSpan.Zero;
        while (watch.Elapsed < timeout)
        {
            if (!process.IsRunning)
                return HealthState.Stopped;

            var state = await part.ProbeAsync(context, process, CancellationToken.None);
            if (state.IsReady())
            {
                context.Say($"{part.Name}: {state} after {watch.Elapsed.TotalSeconds:0} s");
                return state;
            }

            if (watch.Elapsed - said >= SayEvery)
            {
                said = watch.Elapsed;
                context.Say($"{part.Name}: still {state} after {watch.Elapsed.TotalSeconds:0} s");
            }

            await Task.Delay(Interval);
        }

        return HealthState.Unknown;
    }
}
