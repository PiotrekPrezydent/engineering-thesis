using Dara.Measurements.Analysis;

namespace Dara.Measurements.UnitTests;

// the numbers of the thesis: every expected value here was computed by hand or comes from a table
public class StatisticsTests
{
    [Theory]
    [InlineData(8, 10, 0.8, 0.4902, 0.9433)]
    [InlineData(0, 10, 0, 0, 0.2775)]
    [InlineData(10, 10, 1, 0.7225, 1)]
    public void ShareHasTheIntervalOfWilson(int successes, int attempts, double share, double low, double high)
    {
        var actual = Statistics.Wilson(successes, attempts);

        Assert.Equal(share, actual.Share, 4);
        Assert.Equal(low, actual.Low, 4);
        Assert.Equal(high, actual.High, 4);
    }

    // C(successes, k) / C(attempts, k)
    [Theory]
    [InlineData(2, 3, 1, 2.0 / 3)]
    [InlineData(2, 3, 2, 1.0 / 3)]
    [InlineData(2, 3, 3, 0)]
    [InlineData(4, 5, 3, 0.4)]
    [InlineData(5, 5, 5, 1)]
    public void ChanceThatAllOfTheDrawnAttemptsAreCorrect(int successes, int attempts, int k, double chance)
    {
        Assert.Equal(chance, Statistics.PassAll(successes, attempts, k), 9);
    }

    [Theory]
    [InlineData(20, 95, 19)]
    [InlineData(21, 95, 20)]
    [InlineData(10, 95, 10)]
    [InlineData(5, 50, 3)]
    [InlineData(3, 0, 1)]
    public void PercentileIsAMeasuredValue(int count, int percent, double value)
    {
        Assert.Equal(value, Statistics.NearestRank(OneTo(count), percent));
    }

    [Fact]
    public void QuantileLiesOnTheLineBetweenTwoValues()
    {
        Assert.Equal(1.75, Statistics.Quantile([1, 2, 3, 4], 0.25), 9);
        Assert.Equal(2.5, Statistics.Median([1, 2, 3, 4]), 9);
        Assert.Equal(4, Statistics.Quantile([1, 2, 3, 4], 1), 9);
    }

    // a lost message is an infinite time
    [Fact]
    public void LostMessageMovesTheMedianInsteadOfVanishing()
    {
        Assert.Equal(double.PositiveInfinity, Statistics.Median([1, double.PositiveInfinity, double.PositiveInfinity]));
        Assert.Equal(double.PositiveInfinity, Statistics.Median([1, double.PositiveInfinity]));
        Assert.Equal(2, Statistics.Median([1, 2, double.PositiveInfinity]));
    }

    [Theory]
    [InlineData(8, 1, 8)]
    [InlineData(10, 1, 10)]
    [InlineData(100, 40, 61)]
    public void MedianHasAnIntervalOfRanks(int count, double low, double high)
    {
        Assert.Equal((low, high), Statistics.MedianInterval(OneTo(count)));
    }

    [Fact]
    public void FewValuesGiveNoIntervalOfTheMedian()
    {
        Assert.Null(Statistics.MedianInterval(OneTo(7)));
    }

    [Fact]
    public void WhiskersEndAtTheLastValueNearTheBox()
    {
        var box = Statistics.Box([1, 2, 3, 4, 5, 6, 7, 8, 9, 30]);

        Assert.Equal((3.25, 5.5, 7.75), (box.LowerQuartile, box.Median, box.UpperQuartile));
        Assert.Equal((1, 9), (box.LowerWhisker, box.UpperWhisker));
        Assert.Equal([30], box.Outliers);
    }

    private static double[] OneTo(int count) => Enumerable.Range(1, count).Select(i => (double)i).ToArray();
}
