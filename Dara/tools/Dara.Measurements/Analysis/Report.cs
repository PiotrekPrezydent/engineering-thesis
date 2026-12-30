using System.Globalization;
using System.Text;

namespace Dara.Measurements.Analysis;

// text of summary.md; the tables have the headings and the decimal comma of the thesis
public sealed class Report
{
    private static readonly NumberFormatInfo Polish = new() { NumberDecimalSeparator = "," };
    private readonly StringBuilder _text = new();

    public static string Number(double value, string format = "0.0")
    {
        return double.IsInfinity(value) ? "∞" : value.ToString(format, Polish);
    }

    public void Line(string text) => _text.Append(text).Append("\n\n");

    public void Table(string title, string[] headings, IEnumerable<string[]> rows)
    {
        _text.Append("## ").Append(title).Append("\n\n");
        Row(headings);
        Row(headings.Select(_ => "---"));
        foreach (var row in rows)
            Row(row);
        _text.Append('\n');

        void Row(IEnumerable<string> cells) => _text.Append("| ").AppendJoin(" | ", cells).Append(" |\n");
    }

    public override string ToString() => _text.ToString().TrimEnd('\n') + "\n";
}
