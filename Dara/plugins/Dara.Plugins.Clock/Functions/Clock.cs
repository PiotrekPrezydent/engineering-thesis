using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Dara.Plugins.Clock.Functions;

// sample plugin: the time of the device and waiting between the steps of a plan. The time zone of the results is a
// preference of the installation, empty is the zone of the device; the longest wait is a hidden limit of the device,
// kept below the time the server gives a call
public class Clock
{
    private const int CountdownStepSeconds = 10;

    public DateTimeOffset Now([StringLength(60)] string timeZone = "", string timeZoneId = "")
    {
        var zone = timeZone.Trim().Length > 0 ? Zone(timeZone, nameof(timeZone)) : Zone(timeZoneId, nameof(timeZoneId));
        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        Console.WriteLine($"now {now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)} ({zone.Id})");
        return now;
    }

    public async Task<int> Wait([Range(1, 600)] int seconds, int maxWaitSeconds = 60, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWaitSeconds, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 1);
        var total = Math.Min(seconds, maxWaitSeconds);
        Console.WriteLine(total < seconds ? $"waiting {total} s, the most this device waits ({seconds} s asked)" : $"waiting {total} s");

        for (var left = total; left > 0; left -= CountdownStepSeconds)
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(CountdownStepSeconds, left)), cancellationToken);
            if (left > CountdownStepSeconds)
                Console.WriteLine($"{left - CountdownStepSeconds} s left");
        }

        Console.WriteLine($"waited {total} s");
        return total;
    }

    public string TimeUntil(TimeOnly time, string timeZoneId = "")
    {
        var zone = Zone(timeZoneId, nameof(timeZoneId));
        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        var today = DateOnly.FromDateTime(now.DateTime);
        var day = today.ToDateTime(time) > now.DateTime ? today : today.AddDays(1);
        var target = day.ToDateTime(time);
        var left = new DateTimeOffset(target, zone.GetUtcOffset(target)) - now;
        var result = $"{Describe(left)} until {time.ToString("HH:mm", CultureInfo.InvariantCulture)} {(day == today ? "today" : "tomorrow")} ({zone.Id})";
        Console.WriteLine(result);
        return result;
    }

    // an empty zone is the zone of the device; ids like Europe/Warsaw and Central European Standard Time both work
    private static TimeZoneInfo Zone(string id, string parameter)
    {
        if (id.Trim().Length == 0)
            return TimeZoneInfo.Local;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ArgumentException($"{id.Trim()} is not a time zone, use an id like Europe/Warsaw", parameter);
        }
    }

    private static string Describe(TimeSpan left)
    {
        if (left < TimeSpan.FromMinutes(1))
            return "less than a minute";

        // whole minutes rounded up, so a time two minutes ahead is 2 min and not 1 min and some seconds
        var minutes = (int)Math.Ceiling(left.TotalMinutes);
        return minutes >= 60
            ? string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60} min")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes} min");
    }
}
