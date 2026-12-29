using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Infrastructure.Releases;

namespace Dara.Modules.Plugins.IntegrationTests;

// the sample plugins of plugins, built as files next to the tests, pass the reader
public class ExamplePluginsTests
{
    private static readonly MetadataPluginAssemblyReader Reader = new();

    [Theory]
    [InlineData("Dara.Plugins.Files", new[] { "Files.CreateTextFile", "Files.ReadTextFile", "Files.ListFiles", "Files.DeleteFile" })]
    [InlineData("Dara.Plugins.Lights", new[] { "Lights.Switch", "Lights.SetBrightness", "Lights.SetColor", "Lights.GetLights" })]
    [InlineData("Dara.Plugins.Music", new[] { "Music.Play", "Music.Pause", "Music.Skip", "Music.SetVolume", "Music.NowPlaying" })]
    [InlineData("Dara.Plugins.RoomComputer",
        new[] { "RoomComputer.OpenPresentation", "RoomComputer.SwitchProjector", "RoomComputer.LockScreen", "RoomComputer.ScheduleShutdown", "RoomComputer.CancelShutdown" })]
    [InlineData("Dara.Plugins.Notes", new[] { "Notes.AddNote", "Notes.AppendToNote", "Notes.ReadNote", "Notes.SearchNotes", "Notes.ListNotes" })]
    [InlineData("Dara.Plugins.Calendar", new[] { "Calendar.AddEvent", "Calendar.GetAgenda", "Calendar.FindFreeSlots", "Calendar.RemoveEvent" })]
    [InlineData("Dara.Plugins.Archive", new[] { "Archive.CreateArchive", "Archive.ExtractArchive", "Archive.ListArchive" })]
    [InlineData("Dara.Plugins.Calculator", new[] { "Calculator.Evaluate", "Calculator.ConvertUnit" })]
    [InlineData("Dara.Plugins.Randomizer",
        new[] { "Randomizer.RollDice", "Randomizer.PickRandom", "Randomizer.SplitIntoTeams", "Randomizer.FlipCoin" })]
    [InlineData("Dara.Plugins.Clock",
        new[] { "Clock.Now", "Clock.Wait", "Clock.TimeUntil", "Timers.StartTimer", "Timers.ListTimers", "Timers.CancelTimer" })]
    [InlineData("Dara.Plugins.Announcer", new[] { "Announcer.ShowBanner", "Announcer.ShowMessage", "Announcer.Countdown" })]
    [InlineData("Dara.Plugins.SystemMonitor",
        new[] { "SystemMonitor.GetSnapshot", "SystemMonitor.GetTopProcesses", "SystemMonitor.FindProcess" })]
    [InlineData("Dara.Plugins.Apps", new[] { "Apps.ListApps", "Apps.StartApp", "Apps.StopApp", "Apps.IsRunning" })]
    [InlineData("Dara.Plugins.QrCode", new[] { "QrCode.ShowQrCode", "QrCode.SaveQrCodeSvg", "QrCode.ShowWifiQrCode" })]
    [InlineData("Dara.Plugins.Weather", new[] { "Weather.GetCurrentWeather", "Weather.GetForecast", "Weather.GetRainChance" })]
    [InlineData("Dara.Plugins.Wikipedia", new[] { "Wikipedia.GetSummary", "Wikipedia.Search", "Wikipedia.GetOnThisDay" })]
    [InlineData("Dara.Plugins.WebReader",
        new[] { "WebReader.GetPageText", "WebReader.GetPageOutline", "WebReader.FindOnPage", "WebReader.ListLinks" })]
    [InlineData("Dara.Plugins.Feeds", new[] { "Feeds.ListFeeds", "Feeds.GetHeadlines", "Feeds.SearchFeeds" })]
    [InlineData("Dara.Plugins.NetworkProbe",
        new[] { "NetworkProbe.Ping", "NetworkProbe.CheckPort", "NetworkProbe.ResolveHost", "NetworkProbe.CheckWebsite" })]
    public void ExamplePluginIsAcceptedWithEveryMethod(string assemblyName, string[] methodKeys)
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, assemblyName + ".dll"));
        var result = Reader.Read(bytes);

        if (result is AssemblyRejected rejected)
        {
            Assert.Fail(string.Join("; ", rejected.Problems));
        }

        var contents = Assert.IsType<AssemblyRead>(result).Contents;
        Assert.Equal(methodKeys.Order(), contents.Methods.Select(m => m.Key).Order());
    }

    // the model and the person who approves the call read only the description of the method
    [Fact]
    public void RoomComputerTellsThatItOnlySimulatesByDefault()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Dara.Plugins.RoomComputer.documentation.json"));

        Assert.All(PluginDocumentationFile.Read(bytes).Methods, method => Assert.Contains("simulated by default", method.Description));
    }

    // a plan of the model must not lose a file that nobody asked to replace
    [Fact]
    public void OnlyTheOwnerOfTheDeviceLetsFilesReplaceAFile()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Dara.Plugins.Files.documentation.json"));

        var overwrite = PluginDocumentationFile.Read(bytes).Methods.SelectMany(m => m.Parameters).Single(p => p.ParameterName == "overwrite");
        Assert.Equal((true, true), (overwrite.IsConfigurable, overwrite.IsHidden));
    }
}
