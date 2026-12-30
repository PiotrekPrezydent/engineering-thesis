using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Identity.Values;
using Dara.Measurements.Common;
using Dara.Measurements.Series;
using Dara.Measurements.Servers;
using Microsoft.Data.SqlClient;

namespace Dara.Measurements.Hub;

// the latency of a group message from the planned moment of sending to its signal at every client. Every run has its own
// start of the server and its own databases; sender and receivers live in this process, so one clock measures all
public sealed class HubMode
{
    public const string SignalsFile = "hub.csv";
    public const string RunsFile = "hub-runs.csv";
    public const string OutboxFile = "hub-outbox.csv";
    public const string QueueFile = "hub-queue.csv";

    private const int TextLength = 100;

    // in time and not in messages, which would be over in a moment at a high rate. The runtime compiles a method again with
    // optimizations after 30 calls, and at one message a second that takes 30 seconds
    private const int WarmUpSeconds = 30;

    private static readonly TimeSpan LostAfter = TimeSpan.FromSeconds(10);

    private static readonly Dictionary<string, string> Headers = new()
    {
        [SignalsFile] = "run,series,n,rate,message_no,receiver,planned_ms,sent_ms,posted_ms,received_ms",
        [RunsFile] = "run,series,n,rate,started_at,messages,failed_posts,lost_signals,unknown_signals,disconnects,longest_queue",
        [OutboxFile] = "run,series,n,rate,message_no,outbox_ms",
        [QueueFile] = "run,series,n,rate,at_ms,length"
    };

    public static async Task RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var options = new Options(args, ["--out", "--points", "--runs", "--messages", "--warm-up", "--seed"], ["--trial"]);
        var points = options.FindList("--points")?.Select(LoadPoint.Parse).ToList() ?? LoadPoint.Method;
        if (points.Count == 0 || points.Distinct().Count() < points.Count)
            throw new Refusal("--points is empty or names a point twice");

        var runs = options.FindNumber("--runs") ?? 5;
        var messages = options.FindNumber("--messages");
        var warmUpSeconds = options.FindNumber("--warm-up") ?? WarmUpSeconds;
        if (runs == 0 || messages == 0)
            throw new Refusal("--runs and --messages are at least 1");

        var build = ServerBuild.Find();
        var isMethod = points.ToHashSet().SetEquals(LoadPoint.Method) && runs == 5 && messages is null && warmUpSeconds == WarmUpSeconds;
        TrialRule.Check(options.Has("--trial"), build, isMethod ? [] : ["other points, runs, numbers of messages or warm-up than in the method"]);

        var sql = SqlServer.FromEnvironment();
        var settings = SeriesSettings.Common(build, await sql.VersionAsync(cancellationToken));
        settings["points"] = new JsonObject(points.Select(p => KeyValuePair.Create(p.Name, (JsonNode?)(messages ?? p.DefaultMessages))));
        settings["runs"] = runs;
        settings["warmUpSeconds"] = warmUpSeconds;
        settings["textLength"] = TextLength;
        settings["lostAfterSeconds"] = LostAfter.TotalSeconds;

        using var series = SeriesFolder.Open(options.Get("--out"), "hub", options.Has("--trial"), settings, options.FindNumber("--seed"),
            seed => RandomOrder.Of(points.SelectMany(p => Enumerable.Range(1, runs).Select(r => $"{p.Name} {r}")).ToList(), seed), Headers);
        Console.WriteLine($"series {series.Definition.Id} in {series.Path}: {series.DoneCount} of {series.Definition.Units.Count} runs done");
        if (series.Remaining.Count == 0)
            return;

        series.BeginSession(args, TimeProvider.System);
        foreach (var unit in series.Remaining)
        {
            var parts = unit.Split(' ');
            var point = LoadPoint.Parse(parts[0]);
            series.Begin(unit);
            var watch = Stopwatch.StartNew();
            await using var stack = new ServerStack(sql, build, series.Definition.Id);
            var (rows, summary) = await MeasureAsync(sql, stack, series.Definition.Id, point, int.Parse(parts[1], CultureInfo.InvariantCulture),
                warmUpSeconds * point.Rate, messages ?? point.DefaultMessages, cancellationToken);
            series.Complete(unit, rows);
            Console.WriteLine($"{series.DoneCount}/{series.Definition.Units.Count} {unit}: {summary}, {watch.Elapsed.TotalSeconds:0} s");
        }

        await ServerStack.RemoveAsync(sql, series.Definition.Id, cancellationToken);
        Console.WriteLine($"done; next: Dara.Measurements analyze {series.Path}");
    }

    private static async Task<(IReadOnlyDictionary<string, string> Rows, string Summary)> MeasureAsync(SqlServer sql, ServerStack stack, string seriesId,
        LoadPoint point, int run, int warmUp, int measured, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        var queuePath = Path.Combine(stack.WorkFolder, "queue.csv");
        await stack.StartAsync(keepData: false, new Dictionary<string, string>
        {
            ["DOTNET_STARTUP_HOOKS"] = typeof(HubMode).Assembly.Location,
            [StartupHook.FileVariable] = queuePath
        }, cancellationToken);

        await using var devices = await Devices.SignInAsync(stack, cancellationToken);
        var receivers = new List<Receiver>();
        for (var i = 1; i <= point.Clients; i++)
            receivers.Add(new Receiver(i, await devices.AddAsync($"Client {i:000}", ClientKinds.Basic, "Other", cancellationToken)));

        await sql.WaitForEmptyQueuesAsync(seriesId, cancellationToken);
        var group = await Devices.GroupAsync("Load", receivers.Select(r => r.Client).ToList(), cancellationToken);
        await sql.WaitForEmptyQueuesAsync(seriesId, cancellationToken);

        // one message through the whole way shows that every client hears the group
        var api = receivers[0].Client.Api.Groups;
        var ready = (await api.SendMessageAsync(group, MessageChannels.Chat, "ready", cancellationToken)).MessageId;
        await Wait.UntilAsync("first message at every client", TimeSpan.FromSeconds(30), () => Task.FromResult(receivers.All(r => r.Has(ready))), cancellationToken);
        await sql.WaitForEmptyQueuesAsync(seriesId, cancellationToken);
        GC.Collect();

        var count = warmUp + measured;
        var disconnects = receivers.Sum(r => r.Disconnects);
        var earlier = receivers.Sum(r => r.SignalCount);
        var sent = new long[count];
        var posted = new long[count];
        var ids = new Guid?[count];
        var posts = new Task[count];
        var failures = new Exception?[count];
        var texts = Enumerable.Range(1, count).Select(i => $"message {i} ".PadRight(TextLength, 'x')).ToArray();

        // the moments of all messages, one second from now
        var start = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        var planned = Enumerable.Range(0, count).Select(i => start + i * Stopwatch.Frequency / point.Rate).ToArray();
        await OpenLoad.RunAsync(planned, i => posts[i] = SendAsync(i), cancellationToken);
        await Task.WhenAll(posts).WaitAsync(TimeSpan.FromMinutes(2), cancellationToken);

        // what is not here a while after the last message is lost
        var expected = earlier + point.Clients * ids.Count(id => id is not null);
        var end = Stopwatch.GetTimestamp();
        while (receivers.Sum(r => r.SignalCount) < expected && Stopwatch.GetElapsedTime(end) < LostAfter)
            await Task.Delay(100, cancellationToken);

        var trafficEnd = Stopwatch.GetTimestamp();
        await sql.WaitForEmptyQueuesAsync(seriesId, cancellationToken);
        var outbox = await ReadOutboxAsync(sql, stack, cancellationToken);
        await Task.Delay(1100, cancellationToken);
        var queue = ReadQueue(queuePath, start, trafficEnd);
        if (queue.Count == 0)
            throw new InvalidOperationException("the server reported no length of the hub queue");

        if (ids.OfType<Guid>().Any(id => !outbox.ContainsKey(id)))
            throw new InvalidOperationException("the outbox has no time of an accepted message");

        var signals = receivers.Select(r => r.Signals()).ToList();
        var known = ids.OfType<Guid>().Append(ready).ToHashSet();
        var place = $"{run},{point.Series},{point.Clients},{point.Rate}";
        var hubRows = new StringBuilder();
        var outboxRows = new StringBuilder();
        var lost = 0;
        for (var i = warmUp; i < count; i++)
        {
            var number = i - warmUp + 1;
            foreach (var (receiver, received) in receivers.Zip(signals))
            {
                long? at = ids[i] is { } id && received.TryGetValue(id, out var moment) ? moment : null;
                if (ids[i] is not null && at is null)
                    lost++;
                hubRows.Append(place).Append(',').Append(Csv.Row(number, receiver.Number, Ms(planned[i]), Ms(sent[i]), ids[i] is null ? null : Ms(posted[i]), at is null ? null : Ms(at.Value)));
            }

            if (ids[i] is { } messageId)
                outboxRows.Append(place).Append(',').Append(Csv.Row(number, outbox[messageId]));
        }

        var failed = failures.Skip(warmUp).Count(f => f is not null);
        var unknown = signals.Sum(s => s.Count(m => m.Value >= start && !known.Contains(m.Key)));
        var longest = queue.Max(q => q.Length);
        disconnects = receivers.Sum(r => r.Disconnects) - disconnects;
        if (failures.FirstOrDefault(f => f is not null) is { } failure)
            Console.Error.WriteLine($"a message was not accepted: {failure.Message}");

        var rows = new Dictionary<string, string>
        {
            [SignalsFile] = hubRows.ToString(),
            [RunsFile] = place + "," + Csv.Row(startedAt, measured, failed, lost, unknown, disconnects, longest),
            [OutboxFile] = outboxRows.ToString(),
            [QueueFile] = string.Concat(queue.Select(q => place + "," + Csv.Row(Ms(q.At), q.Length)))
        };
        return (rows, $"{measured} messages, {failed} not accepted, {lost} signals lost, longest queue {longest}");

        // 0 is the planned moment of the first measured message
        double Ms(long timestamp) => (timestamp - planned[warmUp]) * 1000.0 / Stopwatch.Frequency;

        async Task SendAsync(int i)
        {
            sent[i] = Stopwatch.GetTimestamp();
            try
            {
                var response = await api.SendMessageAsync(group, MessageChannels.Chat, texts[i], cancellationToken).ConfigureAwait(false);
                posted[i] = Stopwatch.GetTimestamp();
                ids[i] = response.MessageId;
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                failures[i] = e;
            }
        }
    }

    // how long each message waited in the outbox of the groups module, by the clock of the server alone
    private static async Task<Dictionary<Guid, double>> ReadOutboxAsync(SqlServer sql, ServerStack stack, CancellationToken cancellationToken)
    {
        var rows = await sql.QueryAsync(stack.GroupsDatabase,
            "SELECT Content, DATEDIFF_BIG(microsecond, OccurredOn, ProcessedDate) / 1000.0 FROM OutboxMessages WHERE ProcessedDate IS NOT NULL",
            r => (Content: r.GetString(0), Time: (double)r.GetDecimal(1)), cancellationToken, Array.Empty<SqlParameter>());
        var times = new Dictionary<Guid, double>();
        foreach (var (content, time) in rows)
        {
            using var json = JsonDocument.Parse(content);
            if (json.RootElement.GetProperty("DomainEvent").TryGetProperty("MessageId", out var id))
                times[id.GetProperty("Value").GetGuid()] = time;
        }

        return times;
    }

    private static List<(long At, int Length)> ReadQueue(string path, long from, long to)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        var lines = reader.ReadToEnd().Split('\n');

        // the last line may be written only in part
        return lines.SkipLast(1).Select(l => l.Trim().Split(','))
            .Select(p => (At: long.Parse(p[0], CultureInfo.InvariantCulture), Length: int.Parse(p[1], CultureInfo.InvariantCulture)))
            .Where(q => q.At >= from && q.At <= to).ToList();
    }
}
