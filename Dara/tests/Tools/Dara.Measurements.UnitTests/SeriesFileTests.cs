using Dara.Measurements.Common;
using Dara.Measurements.Series;

namespace Dara.Measurements.UnitTests;

// the csv of a series is the only copy of days of measurement
public sealed class SeriesFileTests : IDisposable
{
    private const string Rows = "a,b\n1,2\n";

    private readonly string _path = Path.GetTempFileName();

    public void Dispose()
    {
        File.Delete(_path);
    }

    [Fact]
    public void RowsOfAnInterruptedUnitGoAwayAndNewOnesFollowTheRecordedOnes()
    {
        var recorded = Record();
        File.AppendAllText(_path, "3,");

        FileState state;
        using (var file = SeriesFile.Reopen(_path, recorded))
        {
            Assert.Equal(recorded, file.State);
            file.Append("5,6\n");
            state = file.State;
        }

        Assert.Equal(Rows + "5,6\n", File.ReadAllText(_path));
        using var again = SeriesFile.Reopen(_path, state);
        Assert.Equal(state, again.State);
    }

    [Theory]
    [InlineData("a,b\n1,3\n")]
    [InlineData("a,b\n1,3\n4,5\n")]
    [InlineData("a,b\n")]
    public void FileChangedByHandIsRefusedAndStaysAsItIs(string changed)
    {
        var recorded = Record();
        File.WriteAllText(_path, changed);

        Assert.Throws<Refusal>(() => SeriesFile.Reopen(_path, recorded));

        Assert.Equal(changed, File.ReadAllText(_path));
    }

    [Fact]
    public void MissingFileIsRefused()
    {
        var recorded = Record();
        File.Delete(_path);

        Assert.Throws<Refusal>(() => SeriesFile.Reopen(_path, recorded));

        Assert.False(File.Exists(_path));
    }

    private FileState Record()
    {
        File.Delete(_path);
        using var file = SeriesFile.Create(_path, "a,b\n");
        file.Append("1,2\n");
        return file.State;
    }
}
