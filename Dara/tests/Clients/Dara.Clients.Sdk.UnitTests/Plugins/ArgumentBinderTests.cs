using System.Text.Json;
using Dara.Clients.Sdk.Plugins.Execution.Invocation;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

public class ArgumentBinderTests
{
    private static readonly IReadOnlyDictionary<string, string> NoValues = new Dictionary<string, string>();

    [Fact]
    public void FixedValueWinsOverTheArgumentAndADefaultOnlyFillsAGap()
    {
        var fixedValues = new Dictionary<string, string> { ["level"] = "70" };
        var defaultValues = new Dictionary<string, string> { ["room"] = "\"kitchen\"", ["fade"] = "9" };

        var values = Bind(nameof(Sample.Dim), """{ "level": 10, "fade": 1 }""", defaultValues, fixedValues);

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
    [InlineData("07:30", 0, 0)]
    [InlineData("07:30:15", 15, 0)]
    [InlineData("07:30:15.5", 15, 500)]
    public void TimeTakesHoursAndMinutesWithOrWithoutSeconds(string text, int second, int millisecond)
    {
        using var cancellation = new CancellationTokenSource();

        var values = BindWithToken(nameof(Sample.Schedule), $$"""{ "at": "{{text}}" }""", cancellation.Token);

        Assert.Equal<object?>([new TimeOnly(7, 30, second, millisecond), null, cancellation.Token], values);
    }

    [Fact]
    public void MissingRequiredValueFailsTheStepAndTheErrorNamesTheParameter()
    {
        var error = Assert.Throws<ArgumentBindingException>(() => Bind(nameof(Sample.Dim), """{ "level": 3, "fade": 1 }"""));

        Assert.Contains("room", error.Message);
    }

    [Fact]
    public void NullForAValueTypeAndAWrongTypeFailTheStep()
    {
        Assert.Throws<ArgumentBindingException>(() => Bind(nameof(Sample.Required), """{ "value": null, "maybe": null }"""));
        Assert.Throws<ArgumentBindingException>(() => Bind(nameof(Sample.Required), """{ "value": "seven", "maybe": 1 }"""));
        Assert.Equal<object?>([1, null], Bind(nameof(Sample.Required), """{ "value": 1, "maybe": null }"""));
    }

    private static object?[] Bind(string method, string argumentsJson, IReadOnlyDictionary<string, string>? defaultValues = null,
        IReadOnlyDictionary<string, string>? fixedValues = null)
    {
        var arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argumentsJson)!;
        return ArgumentBinder.Bind(typeof(Sample).GetMethod(method)!, arguments, defaultValues ?? NoValues, fixedValues ?? NoValues, CancellationToken.None);
    }

    private static object?[] BindWithToken(string method, string argumentsJson, CancellationToken token)
    {
        var arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argumentsJson)!;
        return ArgumentBinder.Bind(typeof(Sample).GetMethod(method)!, arguments, NoValues, NoValues, token);
    }
}
