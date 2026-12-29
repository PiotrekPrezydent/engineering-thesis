using System.Text;
using Dara.Measurements.Common;
using Dara.Measurements.Plans;

namespace Dara.Measurements.Analysis;

// how often the plan is right, for every model and category. An error of the provider says nothing about the plan, so it
// is not an attempt and only a column of its own counts it. A plan that came too late is a failed attempt
public static class PlansAnalysis
{
    private static readonly (string Id, string Name)[] Categories =
        [("A", "A jedno wywołanie"), ("B", "B niezależne"), ("C", "C zależne"), ("D", "D wybór urządzenia"), ("E", "E brak funkcji")];

    // HasExpectedEffect: null in a series made before the program had the second measure
    private sealed record Attempt(string RunId, string Model, string Prompt, string Class, bool? HasExpectedEffect)
    {
        public string Category => Prompt[..1];
        public bool IsCorrect => Class == PlanClass.Correct;
    }

    private sealed record ProviderFault(string Model, string Prompt);

    public static IReadOnlyList<(string Name, string Text)> Write(Report report, Func<string, IEnumerable<IReadOnlyDictionary<string, string>>> read)
    {
        var attempts = read(PlansMode.PlansFile).Select(r => new Attempt(r["run_id"], $"{r["provider"]}:{r["model"]}", r["prompt_id"], r["class"],
            r.TryGetValue("expected_effect", out var effect) ? effect == "true" : null)).ToList();

        // an error of the warm-up belongs to no attempt
        var faults = read(PlansMode.ErrorsFile).Where(r => r["repetition"] != PlansMode.WarmUp).Select(r => new ProviderFault($"{r["provider"]}:{r["model"]}", r["prompt_id"])).ToList();
        var models = attempts.Select(a => a.Model).Distinct().Order(StringComparer.Ordinal).ToList();
        foreach (var model in models)
        {
            var own = attempts.Where(a => a.Model == model).ToList();
            var failed = faults.Where(f => f.Model == model).ToList();
            var rows = Categories.Where(c => own.Any(a => a.Category == c.Id))
                .Select(c => QualityRow(c.Name, own.Where(a => a.Category == c.Id).ToList(), failed.Count(f => f.Prompt[..1] == c.Id)))
                .Append(QualityRow("Razem", own, failed.Count));
            report.Table($"Poprawność planów: {model}",
                ["Kategoria", "Próby", "Poprawne", "Odsetek i przedział 95%", "pass^1", "pass^3", "pass^5", "Polecenia zawsze poprawne", "Przekroczony czas", "Błędy dostawcy"], rows);
        }

        if (attempts.All(a => a.HasExpectedEffect is not null))
            WriteEffects(report, attempts, models);
        WriteIntervals(report, attempts, models);

        report.Line("Przekroczony czas to brak planu w limicie serwera i liczy się jako nieudana próba. Błędy dostawcy (sieć, limit zapytań, awaria) są poza próbami, a polecenie wysłano wtedy jeszcze raz; liczba obejmuje też wykonania planów. pass^k liczą tylko polecenia z co najmniej k próbami.");
        report.Line("Przedział Wilsona zakłada niezależne próby, a próby to powtórzenia tych samych poleceń. Dotyczy więc powtarzania tego zestawu poleceń, a nie innych poleceń; różnice między poleceniami pokazują pass^k i kolumna poleceń zawsze poprawnych.");

        var classes = new StringBuilder("model,category,class,count,attempts\n");
        foreach (var model in models)
            foreach (var category in Categories.Where(c => attempts.Any(a => a.Model == model && a.Category == c.Id)))
            {
                var own = attempts.Where(a => a.Model == model && a.Category == category.Id).ToList();
                foreach (var name in PlanClass.All)
                    classes.Append(Csv.Row(model, category.Id, name, own.Count(a => a.Class == name), own.Count));
            }

        report.Table("Klasy prób (dane wykresu są w classes.csv)", ["Model", .. PlanClass.All],
            models.Select(m => new[] { m }.Concat(PlanClass.All.Select(c => $"{attempts.Count(a => a.Model == m && a.Class == c)}")).ToArray()));

        WriteTimes(report, read, models, faults, attempts.ToDictionary(a => a.RunId, a => a.Class));
        WriteExecutions(report, read);
        return [("classes.csv", classes.ToString())];
    }

    // the second measure next to the first one: what the plan would do, not whether it is exactly a plan of the key
    private static void WriteEffects(Report report, List<Attempt> attempts, List<string> models)
    {
        report.Table("Oczekiwany skutek planu", ["Model", "Kategoria", "Próby", "Plan zgodny z kluczem", "Oczekiwany skutek", "Odsetek skutku i przedział 95%"],
            models.SelectMany(model => Categories.Where(c => attempts.Any(a => a.Category == c.Id)).Select(c => Row(model, c.Name, c.Id)).Append(Row(model, "Razem", null))));
        report.Line("Skutek nie zmienia się przez dodatkowy odczyt stanu ani przez nieszkodliwy argument; jedne i drugie wymienia klucz odpowiedzi. Plan z samych odczytów tam, gdzie właściwa jest odpowiedź bez planu, nie ma oczekiwanego skutku.");

        string[] Row(string model, string name, string? category)
        {
            var own = attempts.Where(a => a.Model == model && (category is null || a.Category == category)).ToList();
            var expected = own.Count(a => a.HasExpectedEffect == true);
            return [model, name, $"{own.Count}", $"{own.Count(a => a.IsCorrect)}", $"{expected}", Share(expected, own.Count)];
        }
    }

    // the attempts of a prompt are not independent, so this interval draws whole prompts; both models get the same drawn
    // ones, because they answered the same prompts
    private static void WriteIntervals(Report report, List<Attempt> attempts, List<string> models)
    {
        // a series that still runs may lack a prompt of one model
        var prompts = attempts.GroupBy(a => a.Prompt).Where(g => g.Select(a => a.Model).Distinct().Count() == models.Count).ToList();
        if (prompts.Count < 2)
            return;

        var rows = new List<string[]>();
        AddMeasure("Plan zgodny z kluczem", a => a.IsCorrect);
        if (attempts.All(a => a.HasExpectedEffect is not null))
            AddMeasure("Oczekiwany skutek", a => a.HasExpectedEffect == true);
        report.Table("Przedziały z losowania poleceń", ["Miara", "Model", "Odsetek", "Przedział 95%"], rows);
        report.Line($"Przedział powstaje z {Statistics.Draws} losowań (ziarno {Statistics.DrawSeed}): za każdym razem losuje się ze zwracaniem {prompts.Count} poleceń, każde ze wszystkimi jego próbami i te same dla obu modeli. Obejmuje więc różnice między poleceniami, których nie obejmuje przedział Wilsona. Przedział różnicy, który zawiera zero, nie wskazuje lepszego modelu. Gdy wszystkie polecenia wypadły tak samo, przedział ma zerową szerokość i nic nie mówi.");

        void AddMeasure(string name, Func<Attempt, bool> isGood)
        {
            var counts = models.ToDictionary(m => m, m => prompts.Select(p => (Good: p.Count(a => a.Model == m && isGood(a)), All: p.Count(a => a.Model == m))).ToArray());
            foreach (var model in models)
                AddRow(model, "%", " - ", drawn => ShareOf(model, drawn));
            if (models.Count == 2)
                AddRow($"różnica: {models[0]} - {models[1]}", " p.p.", " do ", drawn => ShareOf(models[0], drawn) - ShareOf(models[1], drawn));

            void AddRow(string label, string unit, string between, Func<IReadOnlyList<int>, double> value)
            {
                var (low, high) = Statistics.Resampled(prompts.Count, value);
                rows.Add([name, label, $"{Report.Number(value(Enumerable.Range(0, prompts.Count).ToList()))}{unit}", $"{Report.Number(low)}{between}{Report.Number(high)}"]);
            }

            double ShareOf(string model, IReadOnlyList<int> drawn) => 100.0 * drawn.Sum(i => counts[model][i].Good) / drawn.Sum(i => counts[model][i].All);
        }
    }

    private static string Share(int count, int all)
    {
        if (all == 0)
            return "-";

        var (value, low, high) = Statistics.Wilson(count, all);
        return $"{Percent(value)}% ({Percent(low)}-{Percent(high)})";

        static string Percent(double value) => Report.Number(value * 100);
    }

    private static string[] QualityRow(string name, List<Attempt> attempts, int faults)
    {
        var correct = attempts.Count(a => a.IsCorrect);
        var prompts = attempts.GroupBy(a => a.Prompt).Select(g => (Correct: g.Count(a => a.IsCorrect), Count: g.Count())).ToList();

        // a series that still runs has not shown yet that a prompt is always right
        var planned = attempts.GroupBy(a => a.Prompt).Max(g => g.Count());
        var always = prompts.Count(p => p.Correct == planned);
        return [name, $"{attempts.Count}", $"{correct}", Share(correct, attempts.Count), Pass(1), Pass(3), Pass(5), $"{always} z {attempts.Select(a => a.Prompt).Distinct().Count()}", $"{attempts.Count(a => a.Class == PlanClass.Timeout)}", $"{faults}"];

        string Pass(int k)
        {
            var enough = prompts.Where(p => p.Count >= k).ToList();
            return enough.Count == 0 ? "-" : Report.Number(enough.Average(p => Statistics.PassAll(p.Correct, p.Count, k)), "0.00");
        }
    }

    private static void WriteTimes(Report report, Func<string, IEnumerable<IReadOnlyDictionary<string, string>>> read, List<string> models, List<ProviderFault> faults, Dictionary<string, string> classes)
    {
        var rows = read(PlansMode.TimesFile).ToList();
        report.Table("Koszt planowania", ["Model", "Próby", "Planowanie, mediana [s]", "Planowanie, p95 [s]", "Tokeny wejścia, średnia", "Tokeny wyjścia, średnia", "Przekroczony czas", "Błędy dostawcy (poza statystyką)"],
            models.Select(model =>
            {
                var own = rows.Where(r => $"{r["provider"]}:{r["model"]}" == model).ToList();
                var finished = own.Where(r => classes[r["run_id"]] != PlanClass.Timeout).ToList();
                var times = own.Select(r => Csv.Number(r["planning_ms"])).OfType<double>().Order().ToList();
                return new[]
                {
                    model, $"{times.Count}", times.Count == 0 ? "-" : Report.Number(Statistics.Median(times) / 1000, "0.000"),
                    times.Count == 0 ? "-" : Report.Number(Statistics.NearestRank(times, 95) / 1000, "0.000"),
                    Mean("input_tokens"), Mean("output_tokens"), $"{own.Count - finished.Count}", $"{faults.Count(f => f.Model == model)}"
                };

                string Mean(string column)
                {
                    var values = finished.Select(r => Csv.Number(r[column])).OfType<double>().ToList();
                    return values.Count == 0 ? "-" : Report.Number(values.Average(), "0");
                }
            }));
        if (rows.All(r => r.ContainsKey("responses")))
            report.Table("Odpowiedzi modelu na jeden plan", ["Model", "Próby", "Odpowiedzi, średnia", "Odpowiedzi, najwięcej", "Próby z odesłanym wywołaniem", "Odesłane wywołania"],
                models.Select(model =>
                {
                    var own = rows.Where(r => $"{r["provider"]}:{r["model"]}" == model).ToList();
                    var responses = own.Select(r => Csv.Number(r["responses"])).OfType<double>().ToList();
                    var rejected = own.Select(r => Csv.Number(r["rejected_calls"])).OfType<double>().ToList();
                    return new[]
                    {
                        model, $"{own.Count}", responses.Count == 0 ? "-" : Report.Number(responses.Average(), "0.00"),
                        responses.Count == 0 ? "-" : $"{responses.Max()}", $"{rejected.Count(r => r > 0)}", $"{rejected.Sum()}"
                    };
                }));
        report.Line("Próba z przekroczonym czasem wchodzi do mediany i p95 z czasem do przerwania, więc jej prawdziwy czas byłby dłuższy. Średnie tokenów jej nie obejmują, bo serwer nie zna tokenów przerwanej odpowiedzi.");
    }

    private static void WriteExecutions(Report report, Func<string, IEnumerable<IReadOnlyDictionary<string, string>>> read)
    {
        var rows = read(PlansMode.ExecutionsFile).OrderBy(r => r["prompt_id"], StringComparer.Ordinal).ThenBy(r => r["model"], StringComparer.Ordinal).ToList();
        if (rows.Count == 0)
            return;

        report.Table("Wykonania planów", ["Polecenie", "Model", "Klasa planu", "Stan", "Planowanie [s]", "Wykonanie [s]"], rows.Select(r => new[]
        {
            r["prompt_id"], $"{r["provider"]}:{r["model"]}", r["class"], r["status"], Seconds(r["planning_ms"]), Seconds(r["execution_ms"])
        }));

        // an older series has no such column, and a plan without a call has no time
        var firstCalls = rows.Select(r => r.TryGetValue("first_call_ms", out var text) ? Csv.Number(text) : null).OfType<double>().Order().ToList();
        if (firstCalls.Count > 0)
        {
            report.Table("Od zatwierdzenia planu do początku pierwszej metody na urządzeniu", ["Wykonania", "Mediana [ms]", "p95 [ms]", "Najdłużej [ms]"],
                [[$"{firstCalls.Count}", Report.Number(Statistics.Median(firstCalls), "0"), Report.Number(Statistics.NearestRank(firstCalls, 95), "0"), Report.Number(firstCalls[^1], "0")]]);
            report.Line("Czas obejmuje zapis decyzji, zlecenie wywołania, sygnał do urządzenia i pobranie wywołania. Serwer i urządzenia działały na jednym komputerze, więc nie obejmuje sieci.");
        }

        static string Seconds(string text) => Csv.Number(text) is { } value ? Report.Number(value / 1000, "0.000") : "-";
    }
}
