using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Dara.Measurements.Hub;

// messages at moments known before the first one. A slow answer does not move the next message, so the time a message
// waited because of the slow ones before it stays in the result (no coordinated omission)
public static class OpenLoad
{
    // send starts the message with the given index and must return at once; the array has the planned moments
    public static Task RunAsync(long[] planned, Action<int> send, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() =>
        {
            var isPrecise = OperatingSystem.IsWindows() && timeBeginPeriod(1) == 0;
            try
            {
                for (var i = 0; i < planned.Length; i++)
                {
                    WaitUntil(planned[i], cancellationToken);
                    send(i);
                }

                done.SetResult();
            }
            catch (Exception e)
            {
                done.SetException(e);
            }
            finally
            {
                if (isPrecise)
                    _ = timeEndPeriod(1);
            }
        })
        { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "open load" }.Start();
        return done.Task;
    }

    // sleep is late by up to about 2 ms, so the last moment is a busy wait
    private static void WaitUntil(long moment, CancellationToken cancellationToken)
    {
        while (true)
        {
            var left = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), moment).TotalMilliseconds;
            if (left <= 0)
                return;

            cancellationToken.ThrowIfCancellationRequested();
            if (left > 3)
                Thread.Sleep((int)Math.Min(left - 2, 200));
            else
                Thread.SpinWait(50);
        }
    }

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint milliseconds);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint milliseconds);
}
