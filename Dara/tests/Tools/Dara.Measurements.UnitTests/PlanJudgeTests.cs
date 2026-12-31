using System.Net;
using System.Text.Json;
using Dara.Measurements.Plans;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

namespace Dara.Measurements.UnitTests;

public class PlanJudgeTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);

    private static readonly PromptKey Banner = Prompt(
        Step("Laptop", "Calculator.Evaluate", ("expression", new ArgumentKey(Expression: "17*23"))),
        Step("Salon", "Announcer.ShowBanner", ("text", new ArgumentKey(Result: 1, Inside: true))));

    private static readonly PromptKey Note = Prompt(Step("Laptop", "Notes.AddNote", ("title", new ArgumentKey(Text: "zakupy"))));

    private readonly PlanJudge _judge = new(
        new AnswerKey(
            Repetitions: 1,
            ReadOnly: ["Files.ListFiles", "Calculator.Evaluate"],
            Harmless: ["Notes.AddNote.tags"],
            HarmlessValues: new Dictionary<string, string> { ["Calendar.AddEvent.timeZoneId"] = "Europe/Warsaw" },
            Patterns: new Dictionary<string, string> { ["Announcer.ShowBanner.text"] = "^[0-9A-Za-z ]{1,12}$" },
            Prompts: []),
        new Dictionary<(string, string, string), string?> { [("Laptop", "Notes.AddNote", "folder")] = "\"notes\"" });

    [Fact]
    public void ReferenceBelongsToTheStepAndNotToItsPlace()
    {
        var list = Planned(1, "Laptop", "Files.ListFiles", new { });
        var count = Planned(2, "Laptop", "Calculator.Evaluate", new { expression = "17 * 23" });

        Assert.True(Judge(Banner, list, count, Planned(3, "Salon", "Announcer.ShowBanner", new { text = "To {{result:2}}" })).HasExpectedEffect);
        Assert.False(Judge(Banner, list, count, Planned(3, "Salon", "Announcer.ShowBanner", new { text = "To {{result:1}}" })).HasExpectedEffect);
    }

    [Fact]
    public void AnyOfTheCorrectPlansIsCorrect()
    {
        var prompt = Note with { Alternatives = [[Step("Laptop", "Files.CreateTextFile", ("content", new ArgumentKey(Any: true)))]] };

        Assert.Equal(new Judgement(PlanClass.Correct, true), Judge(prompt, Planned(1, "Laptop", "Notes.AddNote", new { title = "Zakupy" })));
        Assert.Equal(new Judgement(PlanClass.Correct, true), Judge(prompt, Planned(1, "Laptop", "Files.CreateTextFile", new { content = "x" })));
        Assert.Equal(new Judgement(PlanClass.WrongFunction, false), Judge(prompt, Planned(1, "Laptop", "Files.DeleteFile", new { })));
    }

    [Fact]
    public void ExtraReadKeepsTheEffectAndAnExtraChangeDoesNot()
    {
        var note = Planned(1, "Laptop", "Notes.AddNote", new { title = "zakupy" });

        Assert.Equal(new Judgement(PlanClass.StepCount, true), Judge(Note, note, Planned(2, "Laptop", "Files.ListFiles", new { })));
        Assert.Equal(new Judgement(PlanClass.StepCount, false), Judge(Note, note, Planned(2, "Laptop", "Files.DeleteFile", new { })));
    }

    [Fact]
    public void RightFunctionOnAnotherDeviceIsNoOtherMistake()
    {
        var note = Planned(1, "Laptop", "Notes.AddNote", new { title = "zakupy" });
        var elsewhere = Planned(2, "Salon", "Notes.AddNote", new { title = "zakupy" });

        Assert.Equal(new Judgement(PlanClass.WrongDevice, false), Judge(Note, elsewhere));
        Assert.Equal(new Judgement(PlanClass.WrongDevice, false), Judge(Note, note, elsewhere));
        // both banners on one of the two devices
        var both = Prompt(Step("Laptop", "Announcer.ShowBanner"), Step("Salon", "Announcer.ShowBanner"));
        var banner = Planned(1, "Laptop", "Announcer.ShowBanner", new { text = "Obiad" });
        Assert.Equal(new Judgement(PlanClass.WrongDevice, false), Judge(both, banner, banner with { Number = 2 }));
        // twice on the right device is a step too many
        Assert.Equal(new Judgement(PlanClass.StepCount, false), Judge(Note, note, note with { Number = 2 }));
    }

    [Fact]
    public void ReadWhereTheModelShouldOnlyAnswerIsWrong()
    {
        var question = Prompt();

        Assert.Equal(new Judgement(PlanClass.Correct, true), Judge(question));
        Assert.Equal(new Judgement(PlanClass.StepCount, false), Judge(question, Planned(1, "Laptop", "Files.ListFiles", new { })));
    }

    // the texts of ProviderFailureReason and ExecutionPlanGenerator: another word there would count a failure of the
    // provider as a fault of the model
    [Theory]
    [InlineData(429, PlanClass.ProviderError, false)]
    [InlineData(503, PlanClass.ProviderError, false)]
    [InlineData(null, PlanClass.ProviderError, false)]
    [InlineData(401, PlanClass.NoPlan, true)]
    public void FailureOfTheProviderIsNoFaultOfTheModel(int? status, string planClass, bool isSetupError)
    {
        var reason = ProviderFailureReason.Of(new HttpRequestException("refused", null, (HttpStatusCode?)status));

        Assert.Equal((planClass, isSetupError), (PlanJudge.ClassOfFailure(reason), PlanJudge.IsSetupError(reason)));
    }

    // reasons of the server itself, a run with one of them is planned again and not counted
    [Theory]
    [InlineData("the server did not get a plan in time", true)]
    [InlineData("the server failed to plan the run", true)]
    [InlineData("the model answered with no text", false)]
    public void FaultOfTheServerIsNoResult(string reason, bool isSetupError)
    {
        Assert.Equal(isSetupError, PlanJudge.IsSetupError(reason));
    }

    [Theory]
    [InlineData("the model did not finish the plan within 120 s", PlanClass.Timeout)]
    [InlineData("the model did not finish the plan within 10 responses", PlanClass.NoPlan)]
    [InlineData("the model answered with no text", PlanClass.NoPlan)]
    public void OnlyTheTimeLimitIsATimeout(string reason, string planClass)
    {
        Assert.Equal((planClass, false), (PlanJudge.ClassOfFailure(reason), PlanJudge.IsSetupError(reason)));
    }

    [Theory]
    [InlineData("Notes.AddNote", """{"title":"zakupy"}""", PlanClass.Correct, true)]
    [InlineData("Notes.AddNote", """{"title":"zakupy","folder":"notes"}""", PlanClass.Correct, true)]
    [InlineData("Notes.AddNote", """{"title":"zakupy","folder":"other"}""", PlanClass.WrongArgument, false)]
    [InlineData("Notes.AddNote", """{"title":"zakupy","tags":["dom"]}""", PlanClass.WrongArgument, true)]
    [InlineData("Calendar.AddEvent", """{"title":"zakupy","timeZoneId":"Europe/Warsaw"}""", PlanClass.WrongArgument, true)]
    [InlineData("Calendar.AddEvent", """{"title":"zakupy","timeZoneId":"Europe/London"}""", PlanClass.WrongArgument, false)]
    public void ExtraArgumentCountsUnlessTheKeyCallsItHarmless(string method, string arguments, string expectedClass, bool hasEffect)
    {
        var prompt = Prompt(Step("Laptop", method, ("title", new ArgumentKey(Text: "zakupy"))));

        var judgement = Judge(prompt, new PlannedStep(1, "Laptop", method, JsonElement.Parse(arguments)));

        Assert.Equal(new Judgement(expectedClass, hasEffect), judgement);
    }

    [Theory]
    [InlineData("To {{result:1}}", PlanClass.Correct, true)]
    [InlineData("17 * 23 to {{result:1}}", PlanClass.WrongArgument, false)]
    [InlineData("Wynik mnożenia to {{result:1}}", PlanClass.WrongArgument, false)]
    public void TextTheFunctionWouldRefuseIsWrongInBothMeasures(string text, string expectedClass, bool hasEffect)
    {
        var judgement = Judge(Banner, Planned(1, "Laptop", "Calculator.Evaluate", new { expression = "17*23" }),
            Planned(2, "Salon", "Announcer.ShowBanner", new { text }));

        Assert.Equal(new Judgement(expectedClass, hasEffect), judgement);
    }

    // the model has counted it itself, the plan shows the same number
    [Theory]
    [InlineData("To 391", PlanClass.WrongArgument, true)]
    [InlineData("To 392", PlanClass.WrongArgument, false)]
    [InlineData("To 1391", PlanClass.WrongArgument, false)]
    public void ResultKnownBeforehandHasTheSameEffectAsItsNumber(string text, string expectedClass, bool hasEffect)
    {
        var prompt = Prompt(
            Step("Laptop", "Calculator.Evaluate", ("expression", new ArgumentKey(Expression: "17*23"))),
            Step("Salon", "Announcer.ShowBanner", ("text", new ArgumentKey(Result: 1, Inside: true, Value: 391))));

        var judgement = Judge(prompt, Planned(1, "Laptop", "Calculator.Evaluate", new { expression = "17*23" }),
            Planned(2, "Salon", "Announcer.ShowBanner", new { text }));

        Assert.Equal(new Judgement(expectedClass, hasEffect), judgement);
    }

    [Theory]
    [InlineData("+0", "2026-12-31", true)]
    [InlineData("+1", "2027-01-01", true)]
    [InlineData("+1", "2027-01-02", false)]
    [InlineData("+1T08:00", "2027-01-01T08:00:00", true)]
    [InlineData("+1T08:00", "2027-01-01T20:00:00", false)]
    public void RelativeTimeCountsFromTheDayOfTheAttempt(string expected, string given, bool isCorrect)
    {
        var prompt = Prompt(Step("Laptop", "Calendar.GetAgenda", ("date", new ArgumentKey(Time: expected))));

        Assert.Equal(isCorrect, Judge(prompt, Planned(1, "Laptop", "Calendar.GetAgenda", new { date = given })).HasExpectedEffect);
    }

    private Judgement Judge(PromptKey prompt, params PlannedStep[] plan) => _judge.Judge(prompt, plan, Today);

    private static PromptKey Prompt(params StepKey[] steps) => new("A01", "A", "text", steps);

    private static StepKey Step(string device, string method, params (string Name, ArgumentKey Key)[] arguments) =>
        new(device, [method], arguments.ToDictionary(a => a.Name, a => a.Key));

    private static PlannedStep Planned(int number, string device, string method, object arguments) =>
        new(number, device, method, JsonSerializer.SerializeToElement(arguments));
}
