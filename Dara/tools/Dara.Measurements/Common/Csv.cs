using System.Globalization;
using System.Text;

namespace Dara.Measurements.Common;

// comma, invariant numbers and quotes only where a value needs them, so every tool reads the files the same way
public static class Csv
{
    public static string Row(params object?[] values)
    {
        return string.Join(',', values.Select(Format)) + "\n";
    }

    public static IEnumerable<IReadOnlyDictionary<string, string>> Read(string name, Stream content)
    {
        using var reader = new StreamReader(content);
        var header = ReadRow(reader) ?? throw new Refusal($"{name} is empty");
        while (ReadRow(reader) is { } row)
        {
            if (row.Count != header.Count)
                throw new Refusal($"{name} has a row with {row.Count} values instead of {header.Count}");

            yield return header.Zip(row).ToDictionary(p => p.First, p => p.Second);
        }
    }

    public static double? Number(string text)
    {
        return text.Length == 0 ? null : double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static string Format(object? value)
    {
        var text = value switch
        {
            null => "",
            double number => number.ToString("0.###", CultureInfo.InvariantCulture),
            DateTime time => time.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
        return text.AsSpan().IndexOfAny("\",\r\n") < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
    }

    // null at the end of the file
    private static List<string>? ReadRow(StreamReader reader)
    {
        if (reader.Peek() < 0)
            return null;

        var row = new List<string>();
        var value = new StringBuilder();
        var quoted = false;
        while (true)
        {
            var next = reader.Read();
            if (quoted && next >= 0)
            {
                if (next != '"')
                    value.Append((char)next);
                else if (reader.Peek() == '"')
                    value.Append((char)reader.Read());
                else
                    quoted = false;
            }
            else if (next == '"')
                quoted = true;
            else if (next == ',')
            {
                row.Add(value.ToString());
                value.Clear();
            }
            else if (next is '\n' or < 0)
            {
                row.Add(value.ToString());
                return row;
            }
            else if (next != '\r')
                value.Append((char)next);
        }
    }
}
