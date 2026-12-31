using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Dara.Plugins.Calendar.Configuration;
using Dara.Plugins.Calendar.Storage;

namespace Dara.Plugins.Calendar.Functions;

// sample plugin: the local calendar of the client, personal or the bookings of a room, kept as a file in the data folder of
// the plugin. The name of the calendar and its folder are hidden parameters fixed by the installation; the working hours
// and the time zone are preferences. Times from the model are in the zone of the calendar, results show them there too
public class Calendar
{
    private const string TimePattern = "^([01][0-9]|2[0-3]):[0-5][0-9]$";
    private static readonly TimeSpan SlotStep = TimeSpan.FromMinutes(5);

    public string AddEvent(
        [StringLength(120, MinimumLength = 1)] string title,
        DateTime start,
        [Range(5, 720)] int durationMinutes,
        string place = "",
        string calendarName = "personal",
        string dataFolder = "",
        string timeZoneId = "")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(durationMinutes, 1);
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("an event needs a title", nameof(title));

        var zone = Zone(timeZoneId);
        var startUtc = ToUtc(start, zone);
        var entry = new CalendarFile.Entry(title.Trim(), startUtc, startUtc.AddMinutes(durationMinutes), place.Trim());
        var file = Open(calendarName, dataFolder);
        file.Change(events =>
        {
            var overlapping = events.FirstOrDefault(other => other.Start < entry.End && entry.Start < other.End);
            if (overlapping is not null)
                throw new InvalidOperationException($"{entry.Title} overlaps {Describe(overlapping, zone)}");

            events.Add(entry);
            return true;
        });

        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(entry.Start, zone).DateTime);
        Console.WriteLine(Agenda(file.Read(), day, 1, zone, calendarName));
        return $"added to {calendarName}: {Describe(entry, zone)}";
    }

    public string GetAgenda(
        DateOnly date,
        [Range(1, 7)] int days = 1,
        string calendarName = "personal",
        string dataFolder = "",
        string timeZoneId = "")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        return Agenda(Open(calendarName, dataFolder).Read(), date, days, Zone(timeZoneId), calendarName);
    }

    public string FindFreeSlots(
        DateOnly date,
        [Range(5, 480)] int durationMinutes,
        [Range(1, 10)] int count = 3,
        string calendarName = "personal",
        string dataFolder = "",
        [RegularExpression(TimePattern)] string workdayStart = "08:00",
        [RegularExpression(TimePattern)] string workdayEnd = "18:00",
        string timeZoneId = "")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(durationMinutes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var zone = Zone(timeZoneId);
        var dayStart = Time(workdayStart, nameof(workdayStart));
        var dayEnd = Time(workdayEnd, nameof(workdayEnd));
        if (dayEnd <= dayStart)
            throw new ArgumentException($"the working day ends at {workdayEnd}, before it starts at {workdayStart}", nameof(workdayEnd));

        // a period that has passed is not free any more
        var from = Max(InZone(date, dayStart, zone), RoundUp(DateTimeOffset.UtcNow));
        var to = InZone(date, dayEnd, zone);
        var duration = TimeSpan.FromMinutes(durationMinutes);

        var free = new List<(DateTimeOffset Start, DateTimeOffset End)>();
        var cursor = from;
        foreach (var entry in Open(calendarName, dataFolder).Read().Where(e => e.Start < to && e.End > from).OrderBy(e => e.Start))
        {
            if (entry.Start - cursor >= duration)
                free.Add((cursor, entry.Start));

            cursor = Max(cursor, entry.End);
        }

        if (to - cursor >= duration)
            free.Add((cursor, to));

        var header = $"{calendarName}, {Day(date)}, free for {durationMinutes} minutes between {workdayStart} and {workdayEnd}";
        if (free.Count == 0)
            return $"{header}: nothing";

        return header + ":\n" + string.Join("\n", free.Take(count).Select(period => $"{Clock(period.Start, zone)}-{Clock(period.End, zone)}"));
    }

    public bool RemoveEvent(
        string title,
        DateOnly date,
        TimeOnly? start = null,
        string calendarName = "personal",
        string dataFolder = "",
        string timeZoneId = "")
    {
        var zone = Zone(timeZoneId);
        var file = Open(calendarName, dataFolder);
        var removed = file.Change(events =>
        {
            var found = events.Where(entry => entry.Title.Equals(title.Trim(), StringComparison.OrdinalIgnoreCase)
                                              && DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(entry.Start, zone).DateTime) == date
                                              && (start is null || Clock(entry.Start, zone) == start.Value.ToString("HH:mm", CultureInfo.InvariantCulture))).ToList();
            if (found.Count > 1)
                throw new InvalidOperationException(
                    $"{found.Count} events {title.Trim()} are on this day, give the start of one: {string.Join(", ", found.Select(e => Clock(e.Start, zone)))}");

            return found.Count == 1 && events.Remove(found[0]);
        });

        if (removed)
            Console.WriteLine(Agenda(file.Read(), date, 1, zone, calendarName));

        return removed;
    }

    private static CalendarFile Open(string calendarName, string dataFolder)
    {
        return new CalendarFile(PluginDataFolder.Resolve(dataFolder, "Calendar"), calendarName);
    }

    private static TimeZoneInfo Zone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return TimeZoneInfo.Local;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            throw new ArgumentException($"{timeZoneId} is not a time zone of this device", nameof(timeZoneId));
        }
    }

    private static TimeOnly Time(string value, string name)
    {
        if (!TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new ArgumentException($"{value} is not a time like 08:00", name);

        return time;
    }

    // a time without a zone is a time of the calendar; one in UTC stays as it is
    private static DateTimeOffset ToUtc(DateTime time, TimeZoneInfo zone)
    {
        var utc = time.Kind switch
        {
            DateTimeKind.Utc => time,
            DateTimeKind.Local => time.ToUniversalTime(),
            _ => TimeZoneInfo.ConvertTimeToUtc(time, zone),
        };
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    private static DateTimeOffset InZone(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        return ToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), zone);
    }

    private static DateTimeOffset RoundUp(DateTimeOffset time)
    {
        var ticks = (time.UtcTicks + SlotStep.Ticks - 1) / SlotStep.Ticks * SlotStep.Ticks;
        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b)
    {
        return a > b ? a : b;
    }

    // one line per event, in the order of their start
    private static string Agenda(IEnumerable<CalendarFile.Entry> events, DateOnly date, int days, TimeZoneInfo zone, string calendarName)
    {
        var from = InZone(date, TimeOnly.MinValue, zone);
        var to = InZone(date.AddDays(days), TimeOnly.MinValue, zone);
        var header = days == 1 ? $"{calendarName}, {Day(date)}" : $"{calendarName}, {Day(date)} to {Day(date.AddDays(days - 1))}";
        var lines = events.Where(e => e.Start < to && e.End > from).OrderBy(e => e.Start).Select(e => Describe(e, zone)).ToList();
        if (lines.Count == 0)
            return $"{header}: no events";

        var agenda = new StringBuilder(header).Append(':');
        foreach (var line in lines)
            agenda.Append('\n').Append(line);

        return agenda.ToString();
    }

    private static string Describe(CalendarFile.Entry entry, TimeZoneInfo zone)
    {
        var start = TimeZoneInfo.ConvertTime(entry.Start, zone);
        var place = entry.Place.Length > 0 ? $" ({entry.Place})" : "";
        return $"{Day(DateOnly.FromDateTime(start.DateTime))} {Clock(entry.Start, zone)}-{Clock(entry.End, zone)} {entry.Title}{place}";
    }

    private static string Day(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string Clock(DateTimeOffset time, TimeZoneInfo zone)
    {
        return TimeZoneInfo.ConvertTime(time, zone).ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}
