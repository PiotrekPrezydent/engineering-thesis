using System.Text.Json.Nodes;
using Dara.Measurements.Common;
using Dara.Measurements.Series;
using Microsoft.Extensions.Time.Testing;

namespace Dara.Measurements.UnitTests;

public class SeriesFolderTests
{
    // a time measured over a sleep of the computer is no result, so the series has to say when it slept
    [Fact]
    public void SleepOfTheComputerIsSavedWithTheUnitThatWasRunning()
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
                series.Complete("A1 2", new Dictionary<string, string>());
            }

            Assert.Equal([new Pause(new DateTime(2026, 12, 30, 1, 0, 0, DateTimeKind.Utc), 3600, "A1 2")], SeriesFolder.ReadState(folder).Pauses);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // results of two settings in one file could not be told apart afterwards
    [Theory]
    [InlineData("plans", true, 1, "x", true)]
    [InlineData("plans", true, null, "x", true)]
    [InlineData("hub", true, 1, "x", false)]
    [InlineData("plans", false, 1, "x", false)]
    [InlineData("plans", true, 2, "x", false)]
    [InlineData("plans", true, 1, "y", false)]
    [InlineData("plans", true, 1, null, false)]
    public void SeriesGoesOnOnlyWithItsOwnSettings(string mode, bool isTrial, int? seed, string? model, bool goesOn)
    {
        var folder = Directory.CreateTempSubdirectory("dara-measurements-tests-").FullName;
        try
        {
            Open("plans", openIsTrial: true, 1, "x");

            if (goesOn)
                Open(mode, isTrial, seed, model);
            else
                Assert.Throws<Refusal>(() => Open(mode, isTrial, seed, model));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        void Open(string openMode, bool openIsTrial, int? openSeed, string? openModel)
        {
            var settings = openModel is null ? new JsonObject() : new JsonObject { ["model"] = openModel };
            SeriesFolder.Open(folder, openMode, openIsTrial, settings, openSeed, _ => ["A1 1"], new Dictionary<string, string>()).Dispose();
        }
    }
}
