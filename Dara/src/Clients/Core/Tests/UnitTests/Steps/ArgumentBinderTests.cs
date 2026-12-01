using System.Text.Json;
using Dara.Clients.Core.Steps;
using Dara.Shared.Contracts.Plugins;

namespace Dara.Clients.Core.UnitTests.Steps;

public enum Shade
{
    Warm,
    Cold,
    Blue
}

public class Sample
{
    public string Dim(int level, string room, int fade = 5, Shade shade = Shade.Cold) => $"{level} {room} {fade} {shade}";

    public string Types(Guid id, DateOnly day, TimeOnly time, DateTimeOffset at, Uri link, double ratio, bool on, long big) => "";

    public void Schedule(TimeOnly at, string? note = null, CancellationToken cancellationToken = default) { }

    public void Required(int value, int? maybe) { }
}

public class ArgumentBinderTests
{
    private static readonly IReadOnlyList<ClientBindingDto> NoBindings = [];
    private static readonly IReadOnlyDictionary<string, string> NoVariables = new Dictionary<string, string>();

    [Fact]
    public void FixedVariableWinsOverTheStepAndPresetOnlyFillsAGap()
    {
        var bindings = new List<ClientBindingDto> { new("level", "brightness", "Fixed"), new("room", "room", "Preset"), new("fade", "fade", "Preset") };
        var variables = new Dictionary<string, string> { ["brightness"] = "70", ["room"] = "\"kitchen\"", ["fade"] = "9" };

        var values = Bind(nameof(Sample.Dim), """{ "level": 10, "fade": 1 }""", bindings, variables);

        Assert.Equal<object?>([70, "kitchen", 1, Shade.Cold], values);
    }

    [Fact]
    public void MissingValuesTakeTheDefaultsOfCSharpAndAnEnumDefaultIsItsValue()
    {
        var values = Bind(nameof(Sample.Dim), """{ "level": 3, "room": "hall" }""");

        Assert.Equal<object?>([3, "hall", 5, Shade.Cold], values);
        Assert.IsType<Shade>(values[3]);
    }

    [Fact]
    public void EnumComesAsItsName()
    {
        var values = Bind(nameof(Sample.Dim), """{ "level": 3, "room": "hall", "shade": "Blue" }""");

        Assert.Equal(Shade.Blue, values[3]);
    }

    [Fact]
    public void FormatsOfTheServerAreRead()
    {
        var id = Guid.NewGuid();
        var values = Bind(nameof(Sample.Types),
            $$"""{ "id": "{{id}}", "day": "2026-12-01", "time": "07:30", "at": "2026-12-01T07:30:00+01:00", "link": "https://dara.test/a", "ratio": 0.5, "on": true, "big": 9000000000 }""");

        Assert.Equal<object?>([id, new DateOnly(2026, 12, 1), new TimeOnly(7, 30), new DateTimeOffset(2026, 12, 1, 7, 30, 0, TimeSpan.FromHours(1)),
            new Uri("https://dara.test/a"), 0.5, true, 9000000000L], values);
    }

    [Theory]
    [InlineData("07:30", 7, 30, 0)]
    [InlineData("07:30:15", 7, 30, 15)]
    [InlineData("07:30:15.5", 7, 30, 15)]
    public void TimeTakesHoursAndMinutesWithOrWithoutSeconds(string text, int hour, int minute, int second)
    {
        using var cancellation = new CancellationTokenSource();

        var values = BindWithToken(nameof(Sample.Schedule), $$"""{ "at": "{{text}}" }""", cancellation.Token);

        Assert.Equal(new TimeOnly(hour, minute, second), new TimeOnly(((TimeOnly)values[0]!).Hour, ((TimeOnly)values[0]!).Minute, ((TimeOnly)values[0]!).Second));
        Assert.Null(values[1]);
        Assert.Equal(cancellation.Token, values[2]);
    }

    [Fact]
    public void MissingRequiredValueFailsTheStep()
    {
        var error = Assert.Throws<ArgumentBindingException>(() => Bind(nameof(Sample.Required), """{ "maybe": 1 }"""));

        Assert.Contains("value", error.Message);
    }

    [Fact]
    public void NullForAValueTypeAndAWrongTypeFailTheStep()
    {
        Assert.Throws<ArgumentBindingException>(() => Bind(nameof(Sample.Required), """{ "value": null, "maybe": null }"""));
        Assert.Throws<ArgumentBindingException>(() => Bind(nameof(Sample.Required), """{ "value": "seven", "maybe": 1 }"""));
        Assert.Equal<object?>([1, null], Bind(nameof(Sample.Required), """{ "value": 1, "maybe": null }"""));
    }

    private static object?[] Bind(string method, string argumentsJson, IReadOnlyList<ClientBindingDto>? bindings = null,
        IReadOnlyDictionary<string, string>? variables = null)
    {
        var arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argumentsJson)!;
        return ArgumentBinder.Bind(typeof(Sample).GetMethod(method)!, arguments, bindings ?? NoBindings, variables ?? NoVariables, CancellationToken.None);
    }

    private static object?[] BindWithToken(string method, string argumentsJson, CancellationToken token)
    {
        var arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argumentsJson)!;
        return ArgumentBinder.Bind(typeof(Sample).GetMethod(method)!, arguments, NoBindings, NoVariables, token);
    }
}
