using System.Globalization;
using System.Text;
using Dara.Measurements.Common;
using Dara.Measurements.Hub;

namespace Dara.Measurements.Analysis;

// a message is as late as its last receiver; one that a client never got, or the server did not accept, is infinitely
// late. The numbers of a setting are made from its runs, because one run is one start of the server
public static class HubAnalysis
{
    // a run is steady when the medians of its first and its last quarter differ by no more than this share
    private const double SteadyDrift = 0.2;

    private sealed record RunId(string Series, int Clients, int Rate, int Number);

    private sealed record Run(RunId Id, IReadOnlyList<double> Latencies, double FirstQuarter, double LastQuarter, double ReceiverMedian, IReadOnlyList<double> Http, IReadOnlyList<double> Outbox, double Lag, IReadOnlyDictionary<string, string> Facts)
    {
        public double Median { get; } = Statistics.Median(Latencies);
        public double P95 { get; } = Statistics.NearestRank(Latencies, 95);

        // how much later the last quarter is than the first; equal also when both are infinite
        public double Drift { get; } = FirstQuarter == LastQuarter ? 0 : LastQuarter / FirstQuarter - 1;
        public bool IsSteady => Math.Abs(Drift) <= SteadyDrift;
        public int Fact(string name) => int.Parse(Facts[name], CultureInfo.InvariantCulture);
    }

    private sealed class Message
    {
        public double Latency = double.NegativeInfinity;
        public double Http;
        public double Lag;
    }

    public static IReadOnlyList<(string Name, string Text)> Write(Report report, Func<string, IEnumerable<IReadOnlyDictionary<string, string>>> read)
    {
        var runs = ReadRuns(read);
        var settings = runs.GroupBy(r => (r.Id.Series, r.Id.Clients, r.Id.Rate)).OrderBy(g => g.Key).ToList();
        report.Table("Opóźnienie rozgłaszania", ["N", "Tempo [1/s]", "Biegi", "Mediana [ms] (min-max z biegów)", "p95 [ms]", "Maksimum [ms]", "Utracone sygnały", "Najdłuższa kolejka"],
            settings.Select(g => new[]
            {
                $"{g.Key.Clients}", $"{g.Key.Rate}", $"{g.Count()}",
                $"{Middle(g, r => r.Median)} ({Report.Number(g.Min(r => r.Median))}-{Report.Number(g.Max(r => r.Median))})",
                Middle(g, r => r.P95), Report.Number(g.Max(r => r.Latencies[^1])), $"{g.Sum(r => r.Fact("lost_signals"))}", $"{g.Max(r => r.Fact("longest_queue"))}"
            }));
        report.Line("Opóźnienie wiadomości: od planowanej chwili wysłania do sygnału u ostatniego odbiorcy. Mediana i p95 to mediany z wartości biegów, maksimum i kolejka to największe wartości ze wszystkich biegów, straty to suma.");

        report.Table("Etapy i kontrola pomiaru", ["N", "Tempo [1/s]", "Odbiorca, mediana [ms]", "Odpowiedź HTTP, mediana [ms]", "Skrzynka nadawcza, mediana [ms]", "Spóźnienie nadawcy, maks. [ms]", "Nieprzyjęte wiadomości", "Nieznane sygnały", "Rozłączenia"],
            settings.Select(g => new[]
            {
                $"{g.Key.Clients}", $"{g.Key.Rate}", Middle(g, r => r.ReceiverMedian), Middle(g.Where(r => r.Http.Count > 0), r => Statistics.Median(r.Http)),
                Middle(g.Where(r => r.Outbox.Count > 0), r => Statistics.Median(r.Outbox)), Report.Number(g.Max(r => r.Lag)),
                $"{g.Sum(r => r.Fact("failed_posts"))}", $"{g.Sum(r => r.Fact("unknown_signals"))}", $"{g.Sum(r => r.Fact("disconnects"))}"
            }));

        report.Table("Stabilność w czasie biegu", ["N", "Tempo [1/s]", "Pierwsza ćwiartka, mediana [ms]", "Ostatnia ćwiartka, mediana [ms]", "Zmiana [%] (skrajne biegi)", "Biegi stabilne"],
            settings.Select(g => new[]
            {
                $"{g.Key.Clients}", $"{g.Key.Rate}", Middle(g, r => r.FirstQuarter), Middle(g, r => r.LastQuarter),
                $"{Middle(g, r => r.Drift * 100)} (od {Report.Number(g.Min(r => r.Drift) * 100)} do {Report.Number(g.Max(r => r.Drift) * 100)})",
                $"{g.Count(r => r.IsSteady)} z {g.Count()}"
            }));
        report.Line($"Ćwiartki to kolejne wiadomości pomiaru, bez rozgrzewki. Bieg jest stabilny, gdy mediany pierwszej i ostatniej ćwiartki różnią się najwyżej o {Report.Number(SteadyDrift * 100, "0")}%. Spadek we wszystkich biegach oznacza za krótką rozgrzewkę, wzrost rosnącą zaległość, a zmiana w pojedynczym biegu zwykle inną pracę komputera w tym czasie.");

        return [("runs.csv", RunRows(runs)), ("boxplot.csv", BoxRows(runs))];
    }

    private static List<Run> ReadRuns(Func<string, IEnumerable<IReadOnlyDictionary<string, string>>> read)
    {
        var facts = read(HubMode.RunsFile).ToDictionary(IdOf);
        var outbox = read(HubMode.OutboxFile).GroupBy(IdOf).ToDictionary(g => g.Key, g => Sorted(g.Select(r => Csv.Number(r["outbox_ms"])!.Value)));
        var messages = facts.Keys.ToDictionary(id => id, _ => new Dictionary<string, Message>());
        var receivers = facts.Keys.ToDictionary(id => id, _ => new List<double>());
        foreach (var row in read(HubMode.SignalsFile))
        {
            var id = IdOf(row);
            var planned = Csv.Number(row["planned_ms"])!.Value;
            var latency = Csv.Number(row["received_ms"]) - planned ?? double.PositiveInfinity;
            receivers[id].Add(latency);
            if (!messages[id].TryGetValue(row["message_no"], out var message))
            {
                var sent = Csv.Number(row["sent_ms"])!.Value;
                messages[id][row["message_no"]] = message = new Message { Lag = sent - planned, Http = Csv.Number(row["posted_ms"]) - sent ?? double.PositiveInfinity };
            }

            message.Latency = Math.Max(message.Latency, latency);
        }

        return facts.OrderBy(f => f.Key.Series, StringComparer.Ordinal).ThenBy(f => f.Key.Clients).ThenBy(f => f.Key.Rate).ThenBy(f => f.Key.Number).Select(f =>
        {
            var own = messages[f.Key].OrderBy(m => int.Parse(m.Key, CultureInfo.InvariantCulture)).Select(m => m.Value).ToList();
            var expected = int.Parse(f.Value["messages"], CultureInfo.InvariantCulture);
            if (own.Count != expected || receivers[f.Key].Count != expected * f.Key.Clients)
                throw new Refusal($"run {f.Key} has {own.Count} messages and {receivers[f.Key].Count} signals instead of {expected} and {expected * f.Key.Clients}");

            var quarter = Math.Max(1, own.Count / 4);
            return new Run(f.Key, Sorted(own.Select(m => m.Latency)), MedianOf(own.Take(quarter)), MedianOf(own.TakeLast(quarter)), Statistics.Median(Sorted(receivers[f.Key])),
                Sorted(own.Select(m => m.Http).Where(double.IsFinite)), outbox.GetValueOrDefault(f.Key) ?? [], own.Max(m => m.Lag), f.Value);
        }).ToList();

        static double MedianOf(IEnumerable<Message> part) => Statistics.Median(Sorted(part.Select(m => m.Latency)));
    }

    private static string RunRows(List<Run> runs)
    {
        var text = new StringBuilder("series,n,rate,run,messages,median_ms,median_low_ms,median_high_ms,p95_ms,max_ms,first_quarter_median_ms,last_quarter_median_ms,receiver_median_ms,http_median_ms,http_p95_ms,outbox_median_ms,outbox_p95_ms,sender_lag_max_ms,failed_posts,lost_signals,unknown_signals,disconnects,longest_queue\n");
        foreach (var run in runs)
        {
            var interval = Statistics.MedianInterval(run.Latencies);
            text.Append(Csv.Row(run.Id.Series, run.Id.Clients, run.Id.Rate, run.Id.Number, run.Latencies.Count, run.Median, interval?.Low, interval?.High, run.P95, run.Latencies[^1], run.FirstQuarter, run.LastQuarter, run.ReceiverMedian,
                At(run.Http, Statistics.Median), At(run.Http, v => Statistics.NearestRank(v, 95)), At(run.Outbox, Statistics.Median), At(run.Outbox, v => Statistics.NearestRank(v, 95)), run.Lag,
                run.Fact("failed_posts"), run.Fact("lost_signals"), run.Fact("unknown_signals"), run.Fact("disconnects"), run.Fact("longest_queue")));
        }

        return text.ToString();

        static double? At(IReadOnlyList<double> values, Func<IReadOnlyList<double>, double> measure) => values.Count == 0 ? null : measure(values);
    }

    // one box for every number of clients of series A, from the messages of all its runs
    private static string BoxRows(List<Run> runs)
    {
        var text = new StringBuilder("n,messages,lower_whisker_ms,lower_quartile_ms,median_ms,upper_quartile_ms,upper_whisker_ms,outliers_ms\n");
        foreach (var group in runs.Where(r => r.Id.Series == "A").GroupBy(r => r.Id.Clients))
        {
            var values = Sorted(group.SelectMany(r => r.Latencies));
            var box = Statistics.Box(values);
            text.Append(Csv.Row(group.Key, values.Count, box.LowerWhisker, box.LowerQuartile, box.Median, box.UpperQuartile, box.UpperWhisker,
                string.Join(' ', box.Outliers.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)))));
        }

        return text.ToString();
    }

    private static string Middle(IEnumerable<Run> runs, Func<Run, double> measure)
    {
        var values = Sorted(runs.Select(measure));
        return values.Count == 0 ? "-" : Report.Number(Statistics.Median(values));
    }

    private static List<double> Sorted(IEnumerable<double> values) => values.Order().ToList();

    private static RunId IdOf(IReadOnlyDictionary<string, string> row)
    {
        return new RunId(row["series"], int.Parse(row["n"], CultureInfo.InvariantCulture), int.Parse(row["rate"], CultureInfo.InvariantCulture), int.Parse(row["run"], CultureInfo.InvariantCulture));
    }
}
