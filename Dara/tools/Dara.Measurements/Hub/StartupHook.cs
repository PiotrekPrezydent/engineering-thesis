using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;

// runs inside Dara.Api: DOTNET_STARTUP_HOOKS loads this dll before Main and calls Initialize, so the class has no
// namespace and uses only the base library. It writes the length of the hub queue every 100 ms with the clock that the
// program outside uses too, a peak shorter than that can be missed
internal static class StartupHook
{
    public const string FileVariable = "DARA_MEASUREMENTS_QUEUE_FILE";
    private const string Gauge = "dara.hub.delivery_queue.length";

    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable(FileVariable) is { Length: > 0 } path)
            new Thread(() => Sample(path)) { IsBackground = true, Name = "queue length" }.Start();
    }

    // an error here must not stop the server: the program outside finds an empty file and says so
    private static void Sample(string path)
    {
        try
        {
            using var file = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite));
            using var listener = new MeterListener();
            listener.InstrumentPublished = (instrument, self) =>
            {
                if (instrument.Name == Gauge)
                    self.EnableMeasurementEvents(instrument);
            };
            listener.SetMeasurementEventCallback<int>((_, length, _, _) =>
                file.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Stopwatch.GetTimestamp()},{length}")));
            listener.Start();

            for (var i = 1; ; i++)
            {
                // asks the gauge in this thread; until the server has made it, nothing is written
                listener.RecordObservableInstruments();
                if (i % 10 == 0)
                    file.Flush();
                Thread.Sleep(100);
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"the length of the hub queue cannot be read: {e}");
        }
    }
}
