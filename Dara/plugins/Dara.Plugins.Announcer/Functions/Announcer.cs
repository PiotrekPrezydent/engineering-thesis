using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Globalization;
using Dara.Plugins.Announcer.Rendering;
using Dara.Plugins.Announcer.Values;

namespace Dara.Plugins.Announcer.Functions;

// sample plugin: an announcement screen in the console of the plugin process. The name of the screen, the width of the
// frame and the longest countdown are hidden limits of the device; the beep is a preference
public class Announcer
{
    private const int MinWidth = 20;

    // one announcement at a time, so lines and beeps of parallel calls do not mix
    private static readonly Lock ScreenLock = new();

    public string ShowBanner(
        [StringLength(40, MinimumLength = 1)] string text,
        BannerStyle style = BannerStyle.Info,
        string screenName = "screen",
        int width = 80,
        bool beep = true)
    {
        var screen = Screen(screenName);
        CheckWidth(width);
        if (!Enum.IsDefined(style))
            throw new ArgumentOutOfRangeException(nameof(style), "unknown banner style");

        var big = BigLetters.Render(text, width - 4);
        if (big.Count == 0)
            throw new ArgumentException("the text has nothing to show", nameof(text));

        var edge = style switch
        {
            BannerStyle.Warning => '!',
            BannerStyle.Celebration => '*',
            _ => '=',
        };
        var lines = new List<string> { new(edge, width) };
        lines.AddRange(big.Select(row => Side(edge, row, width)));
        lines.Add(new string(edge, width));

        var beeps = (int)style + 1;
        lock (ScreenLock)
        {
            Console.WriteLine(string.Join("\n", lines));
            Signal(beep, beeps, 700 + 250 * beeps);
        }

        return $"{screen}: banner {string.Join(' ', BigLetters.Fold(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))} shown";
    }

    public string ShowMessage(
        [StringLength(60)] string title,
        [StringLength(800)] string text,
        string screenName = "screen",
        int width = 80,
        bool beep = true)
    {
        var screen = Screen(screenName);
        CheckWidth(width);
        var heading = string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var body = Wrap(text, width - 4);
        if (heading.Length == 0 && body.Count == 0)
            throw new ArgumentException("give a title or a text", nameof(title));

        var room = width - 6;
        if (heading.Length > room)
            heading = heading[..(room - 3)] + "...";

        var top = heading.Length == 0
            ? "+" + new string('-', width - 2) + "+"
            : "+- " + heading + " " + new string('-', width - 5 - heading.Length) + "+";
        var lines = new List<string> { top };
        lines.AddRange(body.Select(row => Side('|', row, width)));
        lines.Add("+" + new string('-', width - 2) + "+");

        lock (ScreenLock)
        {
            Console.WriteLine(string.Join("\n", lines));
            Signal(beep, 1, 880);
        }

        return $"{screen}: message {(heading.Length == 0 ? "without title" : heading)} shown";
    }

    public async Task<string> Countdown(
        [Range(5, 3600)] int seconds,
        [StringLength(60)] string label,
        string screenName = "screen",
        int maxCountdownSeconds = 240,
        bool beep = true,
        CancellationToken cancellationToken = default)
    {
        var screen = Screen(screenName);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCountdownSeconds, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 1);
        if (seconds > maxCountdownSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds), $"a countdown runs {maxCountdownSeconds} seconds at most on this screen");

        var name = label.Trim();
        if (name.Length == 0)
            name = "countdown";
        if (name.Any(char.IsControl))
            throw new ArgumentException("the label is one line of text", nameof(label));

        // a line every 10 seconds, then every second for the last 10
        var clock = Stopwatch.StartNew();
        for (var left = seconds; left > 0; left--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (left == seconds || left % 10 == 0 || left <= 10)
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name}: {left} s left"));

            var wait = TimeSpan.FromSeconds(seconds - left + 1) - clock.Elapsed;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var line = $"| {name.ToUpperInvariant()}: TIME IS UP |";
        var border = "+" + new string('=', line.Length - 2) + "+";
        lock (ScreenLock)
        {
            Console.WriteLine(string.Join("\n", border, line, border));
            Signal(beep, 3, 1000);
        }

        return string.Create(CultureInfo.InvariantCulture, $"{screen}: countdown {name} ended after {seconds} s");
    }

    private static string Screen(string screenName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(screenName);
        return screenName.Trim();
    }

    private static void CheckWidth(int width)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, MinWidth);
    }

    private static string Side(char edge, string content, int width)
    {
        return edge + " " + content.PadRight(width - 4) + " " + edge;
    }

    // text lines wrapped at word boundaries to the width, a word wider than the width is broken
    private static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var current = string.Empty;
            foreach (var word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var piece in word.Chunk(width).Select(chunk => new string(chunk)))
                {
                    if (current.Length > 0 && current.Length + 1 + piece.Length > width)
                    {
                        lines.Add(current);
                        current = string.Empty;
                    }

                    current = current.Length == 0 ? piece : current + " " + piece;
                }
            }

            lines.Add(current);
        }

        while (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        while (lines.Count > 0 && lines[0].Length == 0)
            lines.RemoveAt(0);

        return lines;
    }

    // beeps where the console can beep
    private static void Signal(bool beep, int count, int frequency)
    {
        if (!beep || !OperatingSystem.IsWindows())
            return;

        for (var signal = 0; signal < count; signal++)
        {
            Console.Beep(frequency, 250);
            Thread.Sleep(120);
        }
    }
}
