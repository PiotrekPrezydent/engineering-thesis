using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Reflection;

// runs inside Dara.Api: DOTNET_STARTUP_HOOKS loads this dll before Main and calls Initialize, so the class has no
// namespace and uses only the base library. It writes the length of the hub queue every 100 ms with the clock that the
// program outside uses too, a peak shorter than that can be missed
internal static class StartupHook
{
    public const string FileVariable = "DARA_MEASUREMENTS_QUEUE_FILE";
    private const string Gauge = "dara.hub.delivery_queue.length";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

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
            Func<int>? length = null;
            listener.InstrumentPublished = (instrument, _) =>
            {
                if (instrument.Name == Gauge)
                    Volatile.Write(ref length, LengthOf(instrument));
            };
            listener.Start();

            for (var i = 1; ; i++)
            {
                if (Volatile.Read(ref length) is { } read)
                    file.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Stopwatch.GetTimestamp()},{read()}"));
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

    // the gauge itself asks the channel for its count, which a channel with a single reader does not support, so the
    // length comes from the collection inside the channel that the gauge looks at
    private static Func<int> LengthOf(Instrument gauge)
    {
        var queue = ((Delegate)Value(gauge, "_callback")).Target!;
        var items = Value(Value(queue, "_channel"), "_items");
        var count = items.GetType().GetProperty("Count", Private) ?? throw new MissingMemberException(items.GetType().Name, "Count");
        return () => (int)count.GetValue(items)!;
    }

    private static object Value(object owner, string field)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
            if (type.GetField(field, Private | BindingFlags.DeclaredOnly)?.GetValue(owner) is { } value)
                return value;

        throw new MissingFieldException(owner.GetType().Name, field);
    }
}
