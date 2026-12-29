using System.Text;
using Dara.Measurements.Common;
using Dara.Measurements.Series;

namespace Dara.Measurements.Analysis;

// the tables and the data of the figures from the raw files of a series. Nothing here is a source: the folder analysis
// can be deleted and made again
public static class AnalyzeMode
{
    private const string Folder = "analysis";

    public static void Run(IReadOnlyList<string> args)
    {
        if (args.Count != 1 || args[0].StartsWith("--", StringComparison.Ordinal))
            throw new Refusal("analyze needs the folder of one series");

        var path = Path.GetFullPath(args[0]);
        var definition = SeriesFolder.ReadDefinition(path);
        var state = SeriesFolder.ReadState(path);
        if (state.Done.Count == 0)
            throw new Refusal($"{path} has no finished run yet");

        var report = new Report();
        Describe(report, definition, state);
        var files = definition.Mode switch
        {
            "plans" => PlansAnalysis.Write(report, Read),
            "hub" => HubAnalysis.Write(report, Read),
            _ => throw new Refusal($"{path} has a series of an unknown mode: {definition.Mode}")
        };

        var folder = Directory.CreateDirectory(Path.Combine(path, Folder)).FullName;
        foreach (var (name, text) in files.Append(("summary.md", report.ToString())))
            File.WriteAllText(Path.Combine(folder, name), text, new UTF8Encoding(false));

        Console.WriteLine(report);
        Console.WriteLine($"written to {folder}");

        IEnumerable<IReadOnlyDictionary<string, string>> Read(string name) => Csv.Read(name, SeriesFile.ReadRecorded(Path.Combine(path, name), state.Files[name]));
    }

    private static void Describe(Report report, SeriesDefinition definition, SeriesState state)
    {
        report.Line($"# Seria {definition.Id}");
        if (definition.IsTrial)
            report.Line("**Bieg próbny: sprawdza program, nie jest wynikiem pracy.**");
        if (state.Done.Count < definition.Units.Count)
            report.Line($"**Seria niepełna: {state.Done.Count} z {definition.Units.Count} biegów.**");

        report.Line($"Początek {definition.CreatedAt:yyyy-MM-dd HH:mm} UTC, wersja kodu `{definition.Settings["commit"]}` ({definition.Settings["configuration"]}), "
            + $"SQL Server {definition.Settings["sqlServer"]}, ziarno kolejności {definition.Seed}, uruchomień programu {state.Sessions.Count}.");
        foreach (var machine in state.Sessions.Select(s => s.Machine).Distinct())
            report.Line($"Komputer: {machine.Processor}, procesorów logicznych {machine.LogicalProcessors}, pamięć {Report.Number(machine.MemoryGigabytes)} GB, {machine.System}, {machine.Runtime}.");

        // a unit that still runs, or was running when the program was killed, has no rows yet
        var broken = state.Interrupted.Select(u => u.Unit).ToList();
        if (broken.Count > 0)
            report.Line($"Przerwane i powtórzone od początku: {string.Join("; ", broken)}.");

        if (state.Pauses is { Count: > 0 } pauses)
            report.Line($"**Komputer był uśpiony w trakcie serii:** {string.Join("; ", pauses.Select(p => $"{p.From:yyyy-MM-dd HH:mm} UTC na {p.Seconds} s ({p.Unit ?? "między biegami"})"))}.");
        else if (state.Pauses is not null)
            report.Line("Komputer nie był uśpiony w trakcie serii.");
    }
}
