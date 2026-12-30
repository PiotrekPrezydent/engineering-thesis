namespace Dara.Measurements.Series;

public static class RandomOrder
{
    // the same seed gives the same order
    public static IReadOnlyList<string> Of(IEnumerable<string> units, int seed)
    {
        var order = units.ToArray();
        new Random(seed).Shuffle(order);
        return order;
    }
}
