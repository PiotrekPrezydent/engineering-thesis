using System.Globalization;

namespace Dara.DevTools.Interaction;

// the one place that reads the input: numbered choices, numbers in a range and text; the end of the input goes
// back, in a list of choices 0 too, a wrong answer is asked again
public sealed class Prompt
{
    public const string Back = "0";

    private readonly TextReader _input;
    private readonly TextWriter _output;

    public Prompt(TextReader input, TextWriter output)
    {
        _input = input;
        _output = output;
    }

    public static Prompt ForConsole()
    {
        return new Prompt(Console.In, Console.Out);
    }

    public void Say(string text)
    {
        _output.WriteLine(text);
    }

    // null when the input ended
    public string? ReadLine(string label)
    {
        _output.Write($"{label}: ");
        // windows powershell 5.1 puts a bom before the input it pipes to a process
        return _input.ReadLine()?.TrimStart('﻿').Trim();
    }

    public bool TryChoose<T>(string title, IReadOnlyList<T> items, Func<T, string> label, out T chosen)
    {
        chosen = default!;
        if (items.Count == 0)
        {
            Say($"{title}: nothing to choose");
            return false;
        }

        Say(title);
        for (var i = 0; i < items.Count; i++)
            Say($"  {i + 1}. {label(items[i])}");
        Say($"  {Back}. back");

        while (true)
        {
            var read = ReadLine("Choose");
            if (read is null or Back)
                return false;

            if (int.TryParse(read, out var number) && number >= 1 && number <= items.Count)
            {
                chosen = items[number - 1];
                return true;
            }

            Say($"type a number from 1 to {items.Count}, or {Back} to go back");
        }
    }

    // a number in [min, max]; an empty answer takes the default when there is one
    public bool TryNumber(string label, double min, double max, double? defaultValue, out double value)
    {
        value = 0;
        var hint = defaultValue is null ? $"{min}-{max}" : $"{min}-{max}, Enter = {defaultValue}";
        while (true)
        {
            var read = ReadLine($"{label} ({hint})");
            if (read is null)
                return false;

            if (read.Length == 0 && defaultValue is not null)
            {
                value = defaultValue.Value;
                return true;
            }

            if (double.TryParse(read, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= min && value <= max)
                return true;

            Say($"type a number from {min} to {max}");
        }
    }

    // any text; an empty answer takes the default when there is one
    public bool TryText(string label, string? defaultValue, out string value)
    {
        value = "";
        while (true)
        {
            var read = ReadLine(defaultValue is null ? label : $"{label} (Enter = {defaultValue})");
            if (read is null)
                return false;

            if (read.Length > 0 || defaultValue is not null)
            {
                value = read.Length > 0 ? read : defaultValue!;
                return true;
            }
        }
    }
}
