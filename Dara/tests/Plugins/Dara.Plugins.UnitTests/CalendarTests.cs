namespace Dara.Plugins.UnitTests;

public sealed class CalendarTests : IDisposable
{
    private static readonly DateOnly Day = new(2030, 5, 6);

    private readonly WorkingFolder _folder = new();
    private readonly Calendar.Functions.Calendar _calendar = new();

    [Fact]
    public void EventsOfOneCalendarNeverOverlap()
    {
        Add("Lecture", 8);

        Assert.Throws<InvalidOperationException>(() => Add("Meeting", 8, 30));
        Add("Meeting", 9);
        Assert.Equal(["08:00", "09:00"], Hours());
    }

    [Fact]
    public void OneEventIsRemovedAtATime()
    {
        Add("Lecture", 8);
        Add("Lecture", 14);

        var refusal = Assert.Throws<InvalidOperationException>(() => Remove("lecture"));
        Assert.Contains("08:00, 14:00", refusal.Message);
        Assert.Equal(["08:00", "14:00"], Hours());

        Assert.False(Remove("lecture", new TimeOnly(9, 0)));
        Assert.True(Remove("lecture", new TimeOnly(14, 0)));
        Assert.Equal(["08:00"], Hours());
        Assert.True(Remove("lecture"));
        Assert.Empty(Hours());
    }

    public void Dispose() => _folder.Dispose();

    private void Add(string title, int hour, int minute = 0) =>
        _calendar.AddEvent(title, Day.ToDateTime(new TimeOnly(hour, minute)), 60, dataFolder: _folder.Path, timeZoneId: "Europe/Warsaw");

    private bool Remove(string title, TimeOnly? start = null) =>
        _calendar.RemoveEvent(title, Day, start, dataFolder: _folder.Path, timeZoneId: "Europe/Warsaw");

    private IReadOnlyList<string> Hours() =>
        System.Text.RegularExpressions.Regex.Matches(_calendar.GetAgenda(Day, dataFolder: _folder.Path, timeZoneId: "Europe/Warsaw"), @"(\d\d:\d\d)-\d\d:\d\d")
            .Select(m => m.Groups[1].Value)
            .ToList();
}
