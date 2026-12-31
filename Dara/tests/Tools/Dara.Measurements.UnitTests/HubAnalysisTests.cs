using Dara.Measurements.Analysis;
using Dara.Measurements.Common;
using Dara.Measurements.Hub;

namespace Dara.Measurements.UnitTests;

public class HubAnalysisTests
{
    // message, planned, sent, posted and received; two clients get each message
    private static readonly string[] Signals =
    [
        "1,1000,1001,1005,1010", "1,1000,1001,1005,1030",
        "2,2000,2004,2010,2050", "2,2000,2004,2010,2020",
        "3,3000,3000,3006,3040", "3,3000,3000,3006,3010"
    ];

    // half of the receivers got the first message after 10 ms, but the group has it when the last one does
    [Fact]
    public void MessageIsAsLateAsItsLastReceiverFromThePlannedTime()
    {
        var run = RunOf(Signals);

        Assert.Equal(("40", "50", "30", "40", "4"), (run["median_ms"], run["max_ms"], run["first_quarter_median_ms"], run["last_quarter_median_ms"], run["sender_lag_max_ms"]));
    }

    [Fact]
    public void SignalThatNeverCameMakesTheMessageInfinitelyLate()
    {
        var run = RunOf([.. Signals[..^1], "3,3000,3000,3006,"]);

        Assert.Equal((double.PositiveInfinity, "50"), (Csv.Number(run["max_ms"]), run["median_ms"]));
    }

    [Fact]
    public void RunWithoutARowOfASignalIsRefused()
    {
        Assert.Throws<Refusal>(() => RunOf(Signals[..^1]));
    }

    private static IReadOnlyDictionary<string, string> RunOf(string[] signals)
    {
        const string id = "series,n,rate,run";
        var files = new Dictionary<string, string>
        {
            [HubMode.RunsFile] = $"{id},messages,failed_posts,lost_signals,unknown_signals,disconnects,longest_queue\ns,2,1,1,3,0,0,0,0,1\n",
            [HubMode.OutboxFile] = $"{id},outbox_ms\n",
            [HubMode.SignalsFile] = $"{id},message_no,planned_ms,sent_ms,posted_ms,received_ms\n" + string.Concat(signals.Select(s => $"s,2,1,1,{s}\n"))
        };

        var written = HubAnalysis.Write(new Report(), name => Read(name, files[name]));
        return Assert.Single(Read("runs.csv", written.Single(f => f.Name == "runs.csv").Text));
    }

    private static IEnumerable<IReadOnlyDictionary<string, string>> Read(string name, string text)
    {
        return Csv.Read(name, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)));
    }
}
