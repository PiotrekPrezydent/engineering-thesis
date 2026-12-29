using System.Text.Json.Nodes;
using Dara.Measurements.Series;
using Microsoft.Extensions.Time.Testing;

namespace Dara.Measurements.UnitTests;

public class SeriesFolderTests
{
    // a time measured over a sleep of the computer is no result, so the series has to say when it slept
    [Fact]
    public async Task SleepOfTheComputerIsSavedWithTheUnitThatWasRunning()
    {
        var folder = Directory.CreateTempSubdirectory("dara-measurements-tests-").FullName;
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 30, 1, 0, 0, TimeSpan.Zero));
        try
        {
            using (var series = SeriesFolder.Open(folder, "plans", isTrial: true, new JsonObject(), seed: 1, _ => ["A1 1", "A1 2"], new Dictionary<string, string>()))
            {
                series.BeginSession([], clock);
                series.Begin("A1 1");
                series.Complete("A1 1", new Dictionary<string, string>());
                Assert.Equal([], SeriesFolder.ReadState(folder).Pauses);

                series.Begin("A1 2");
                clock.Advance(TimeSpan.FromHours(1));
                // the program looks at the clock every second
                await Task.Delay(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken);
                series.Complete("A1 2", new Dictionary<string, string>());
            }

            Assert.Equal([new Pause(new DateTime(2026, 12, 30, 1, 0, 0, DateTimeKind.Utc), 3600, "A1 2")], SeriesFolder.ReadState(folder).Pauses);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
