using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Dara.Plugins.Clock.State;

namespace Dara.Plugins.Clock.Functions;

// sample plugin, the second class of the same .dll with its own installation parameters: timers that ring in the window of
// the plugin process. How many run at once and how long one runs are hidden limits of the device; the sound is a preference
public class Timers
{
    public DateTimeOffset StartTimer(
        [StringLength(40, MinimumLength = 1)] string label,
        [Range(1, 240)] int minutes,
        int maxTimers = 10,
        int maxMinutes = 240,
        bool beep = true)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTimers, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMinutes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(minutes, 1);
        if (minutes > maxMinutes)
            throw new ArgumentOutOfRangeException(nameof(minutes), $"a timer runs {maxMinutes} minutes at most on this device");

        var name = Label(label);
        var dueAt = TimerBoard.Start(name, TimeSpan.FromMinutes(minutes), maxTimers, ringing => Ring(ringing, beep));
        Console.WriteLine($"timer {name} rings at {Time(dueAt)}");
        return dueAt;
    }

    public string ListTimers()
    {
        var timers = TimerBoard.List();
        var now = DateTimeOffset.Now;
        var result = timers.Count == 0
            ? "no timers run"
            : string.Join("\n", timers.Select(timer => $"{timer.Label}: rings at {Time(timer.DueAt)}, {Left(timer.DueAt - now)} left"));
        Console.WriteLine(result);
        return result;
    }

    public bool CancelTimer([StringLength(40, MinimumLength = 1)] string label)
    {
        var name = Label(label);
        var cancelled = TimerBoard.Cancel(name);
        Console.WriteLine(cancelled ? $"timer {name} cancelled" : $"no timer {name}");
        return cancelled;
    }

    private static string Label(string label)
    {
        var name = label.Trim();
        if (name.Length == 0 || name.Any(char.IsControl))
            throw new ArgumentException("the label is one line of text", nameof(label));

        return name;
    }

    // a frame that stands out in the window, and three beeps where the console can beep
    private static void Ring(string label, bool beep)
    {
        var line = $"| TIMER {label} DONE |";
        var border = "+" + new string('-', line.Length - 2) + "+";
        Console.WriteLine(string.Join("\n", border, line, border));
        if (!beep || !OperatingSystem.IsWindows())
            return;

        for (var signal = 0; signal < 3; signal++)
        {
            Console.Beep(880, 250);
            Thread.Sleep(150);
        }
    }

    private static string Time(DateTimeOffset moment)
    {
        return moment.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private static string Left(TimeSpan left)
    {
        var rounded = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(left.TotalSeconds)));
        return rounded.TotalHours >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)rounded.TotalHours} h {rounded.Minutes} min")
            : string.Create(CultureInfo.InvariantCulture, $"{rounded.Minutes} min {rounded.Seconds} s");
    }
}
