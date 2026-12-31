using Dara.Measurements.Analysis;
using Dara.Measurements.Plans;

namespace Dara.Measurements.UnitTests;

// the interval that draws whole prompts: attempts at one prompt say little about other prompts
public class PlansAnalysisTests
{
    private const int Prompts = 20;

    // the first model answers prompt i right in i of 20 attempts, the second one in the same or in all of them
    [Fact]
    public void MoreRepetitionsOfThePromptsDoNotNarrowTheInterval()
    {
        var once = Interval(Rows(repetitions: 20, i => i, i => i), "google:one");
        var tenTimes = Interval(Rows(repetitions: 200, i => 10 * i, i => 10 * i), "google:one");

        Assert.Equal(once, tenTimes);
        Assert.NotEqual("0,0 - 100,0", once);
    }

    // the seed is constant. About the same comes from the normal curve: 47.5 +- 1.96 * 28.8 / sqrt(20), so 34.9 - 60.1
    [Fact]
    public void SameSeriesAlwaysHasTheSameInterval()
    {
        Assert.Equal("34,8 - 60,0", Interval(Rows(repetitions: 20, i => i, i => i), "google:one"));
    }

    // 5 of the 20 prompts are right in all the three attempts; the error of the warm-up belongs to no attempt
    [Fact]
    public void SummaryOfAModelCountsItsAttemptsPromptsAndErrors()
    {
        var plans = Rows(repetitions: 3, i => i % 4);
        var errors = new[] { PlansMode.WarmUp, "2" }.Select(repetition => new Dictionary<string, string>
        {
            ["provider"] = "google",
            ["model"] = "one",
            ["prompt_id"] = "A00",
            ["repetition"] = repetition
        }).ToList();
        var report = new Report();

        PlansAnalysis.Write(report, name => name switch { PlansMode.PlansFile => plans, PlansMode.ErrorsFile => errors, _ => [] });

        Assert.Contains("| Razem | 60 | 30 | 50,0% (37,7-62,3) | 0,50 | 0,25 | - | 5 z 20 | 0 | 1 |", report.ToString());
    }

    // hard prompts are hard for both, so they must not count as a difference between the models
    [Fact]
    public void ModelsThatAnswerEveryPromptAlikeDoNotDiffer()
    {
        Assert.Equal("0,0 do 0,0", Interval(Rows(repetitions: 20, i => i, i => i), "różnica: google:one - google:two"));
        Assert.StartsWith("-", Interval(Rows(repetitions: 20, i => i, _ => 20), "różnica: google:one - google:two"));
    }

    private static string Interval(IReadOnlyList<Dictionary<string, string>> plans, string label)
    {
        var report = new Report();
        PlansAnalysis.Write(report, name => name == PlansMode.PlansFile ? plans : []);
        var row = report.ToString().Split('\n').Single(l => l.StartsWith($"| Plan zgodny z kluczem | {label} |", StringComparison.Ordinal));
        return row.Split('|')[4].Trim();
    }

    private static List<Dictionary<string, string>> Rows(int repetitions, params Func<int, int>[] correct)
    {
        return correct.SelectMany((count, model) => Enumerable.Range(0, Prompts).SelectMany(i => Enumerable.Range(0, repetitions).Select(r => new Dictionary<string, string>
        {
            ["run_id"] = $"{model}-{i}-{r}",
            ["provider"] = "google",
            ["model"] = model == 0 ? "one" : "two",
            ["prompt_id"] = $"A{i:00}",
            ["class"] = r < count(i) ? PlanClass.Correct : PlanClass.WrongArgument
        }))).ToList();
    }
}
