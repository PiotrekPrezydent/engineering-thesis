namespace Dara.Measurements.Analysis;

// every list of values is sorted; a lost message is an infinite time, so it moves the quantiles instead of vanishing
public static class Statistics
{
    private const double Z = 1.96;
    public const int Draws = 10_000;
    public const int DrawSeed = 1;

    // the share of successes with its 95% interval of Wilson
    public static (double Share, double Low, double High) Wilson(int successes, int attempts)
    {
        double n = attempts;
        var p = successes / n;
        var middle = p + Z * Z / (2 * n);
        var spread = Z * Math.Sqrt(p * (1 - p) / n + Z * Z / (4 * n * n));
        var scale = 1 + Z * Z / n;
        return (p, (middle - spread) / scale, (middle + spread) / scale);
    }

    // the 95% interval of a value of a set, for example of prompts: as many are drawn from it with repetition many times and
    // value gets the numbers of the drawn ones. The seed is constant, so the same data always give the same interval
    public static (double Low, double High) Resampled(int count, Func<IReadOnlyList<int>, double> value)
    {
        var random = new Random(DrawSeed);
        var drawn = new int[count];
        var values = new double[Draws];
        for (var i = 0; i < Draws; i++)
        {
            for (var j = 0; j < count; j++)
                drawn[j] = random.Next(count);
            values[i] = value(drawn);
        }

        Array.Sort(values);
        return (Quantile(values, 0.025), Quantile(values, 0.975));
    }

    // the chance that k attempts drawn from the n made are all correct: C(successes, k) / C(n, k)
    public static double PassAll(int successes, int attempts, int k)
    {
        var chance = 1.0;
        for (var i = 0; i < k; i++)
            chance *= Math.Max(0, successes - i) / (double)(attempts - i);
        return chance;
    }

    public static double Median(IReadOnlyList<double> sorted) => Quantile(sorted, 0.5);

    // the value at the rank, so p95 is a time that was measured
    public static double NearestRank(IReadOnlyList<double> sorted, int percent)
    {
        return sorted[Math.Max(1, (sorted.Count * percent + 99) / 100) - 1];
    }

    // between two values the point is on the line that joins them
    public static double Quantile(IReadOnlyList<double> sorted, double share)
    {
        var place = (sorted.Count - 1) * share;
        var low = sorted[(int)Math.Floor(place)];
        var high = sorted[(int)Math.Ceiling(place)];
        return low == high ? low : low + (high - low) * (place - Math.Floor(place));
    }

    // the 95% interval of the median by ranks, null when there are too few values for it
    public static (double Low, double High)? MedianInterval(IReadOnlyList<double> sorted)
    {
        var n = sorted.Count;
        var low = (int)Math.Floor((n - Z * Math.Sqrt(n)) / 2);
        var high = (int)Math.Ceiling(1 + (n + Z * Math.Sqrt(n)) / 2);
        return low < 1 || high > n ? null : (sorted[low - 1], sorted[high - 1]);
    }

    // the whiskers end at the last value within 1.5 of the box height, everything beyond is a point of its own
    public static BoxPlot Box(IReadOnlyList<double> sorted)
    {
        var (q1, q3) = (Quantile(sorted, 0.25), Quantile(sorted, 0.75));
        var reach = 1.5 * (q3 - q1);
        var inside = sorted.Where(v => v >= q1 - reach && v <= q3 + reach).ToList();
        return new BoxPlot(q1, Median(sorted), q3, inside.Count > 0 ? inside[0] : q1, inside.Count > 0 ? inside[^1] : q3,
            sorted.Where(v => v < q1 - reach || v > q3 + reach).ToList());
    }
}

public sealed record BoxPlot(double LowerQuartile, double Median, double UpperQuartile, double LowerWhisker, double UpperWhisker, IReadOnlyList<double> Outliers);
