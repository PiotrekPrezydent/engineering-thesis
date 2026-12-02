using Dara.Server.Modules.Plugins.Application.Releases;
using Dara.Server.Modules.Plugins.Infrastructure.Releases;

namespace Dara.Server.Modules.Plugins.IntegrationTests;

// the sample plugins of Clients/Plugins, built as files next to the tests, pass the reader with every hint
public class ExamplePluginsTests
{
    private static readonly MetadataPluginAssemblyReader Reader = new();

    [Theory]
    [InlineData("Clients.Plugins.Files", new[] { "Files.CreateTextFile", "Files.ReadTextFile", "Files.ListFiles", "Files.DeleteFile" })]
    [InlineData("Clients.Plugins.Lights", new[] { "Lights.Switch", "Lights.SetBrightness", "Lights.SetColor" })]
    [InlineData("Clients.Plugins.Music", new[] { "Music.Play", "Music.Pause", "Music.Skip", "Music.SetVolume" })]
    [InlineData("Clients.Plugins.RoomComputer",
        new[] { "RoomComputer.OpenPresentation", "RoomComputer.SwitchProjector", "RoomComputer.LockScreen", "RoomComputer.ScheduleShutdown" })]
    public void ExamplePluginIsAcceptedWithDescriptionOfEveryFunctionAndParameter(string assemblyName, string[] functions)
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, assemblyName + ".dll"));

        var result = Reader.Read(bytes);

        if (result is AssemblyRejected rejected)
        {
            Assert.Fail(string.Join("; ", rejected.Problems));
        }

        var contents = Assert.IsType<AssemblyRead>(result).Contents;
        Assert.Equal("1.0.0", contents.Version);
        Assert.Equal(functions.Order(), contents.Functions.Select(f => f.Name).Order());
        Assert.All(contents.Hints, h => Assert.False(string.IsNullOrWhiteSpace(h.Description)));
        Assert.Equal(
            contents.Functions.Sum(f => f.Parameters.Count),
            contents.Hints.Sum(h => h.Parameters.Count));
    }
}
