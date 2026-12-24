using System.Globalization;
using Dara.Measurements.Common;

namespace Dara.Measurements.Hub;

// one setting of the load: how many clients the group has and how many messages a second go to it. Series A changes the
// clients at one message a second, series B the rate at 25 clients; their common point belongs to A
public sealed record LoadPoint(string Series, int Clients, int Rate)
{
    public static readonly IReadOnlyList<LoadPoint> Method =
    [
        .. new[] { 2, 10, 25, 50, 100 }.Select(n => new LoadPoint("A", n, 1)),
        .. new[] { 5, 10, 20, 50 }.Select(r => new LoadPoint("B", 25, r))
    ];

    public string Name => $"{Clients}@{Rate}";

    // 200, and at the higher rates as many as one minute has
    public int DefaultMessages => Math.Max(200, Rate >= 5 ? Rate * 60 : 0);

    public static LoadPoint Parse(string text)
    {
        var parts = text.Split('@');
        if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var clients)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var rate) || clients < 2 || rate < 1)
            throw new Refusal($"a point of --points is clients@messages per second with at least 2 clients, not {text}");

        return new LoadPoint(rate == 1 ? "A" : "B", clients, rate);
    }
}
