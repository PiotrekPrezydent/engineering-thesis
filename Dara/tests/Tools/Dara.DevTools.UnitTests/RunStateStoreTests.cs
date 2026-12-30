using Dara.DevTools.Parts;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.UnitTests;

// the only place that knows which processes the tool started, a lost entry is a process nobody stops
public sealed class RunStateStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"dara-devtools-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void NextCallOfTheToolReadsTheSavedState()
    {
        var api = Part("api") with { ExitCode = 3, Details = new Dictionary<string, string> { ["name"] = "Desk" } };
        Store().Update(_ => new RunState("dev", [api]));

        var read = Read();

        Assert.Equal("dev", read.Seed);
        var part = Assert.Single(read.Parts);
        Assert.Equal(api, part with { Details = api.Details });
        Assert.Equal(api.Details, part.Details);
    }

    [Fact]
    public async Task CallsAtTheSameTimeKeepTheEntriesOfEachOther()
    {
        var names = Enumerable.Range(1, 12).Select(i => $"part-{i}").ToList();

        await Task.WhenAll(names.Select(name => Task.Run(() => Store().Update(s => s with { Parts = [.. s.Parts, Part(name)] }))));

        Assert.Equal(names.Order(), Read().Parts.Select(p => p.Part).Order());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"seed\": \"dev\", \"parts\": [")]
    [InlineData("{}")]
    public void DamagedStateIsAnErrorAndStaysAsItIs(string text)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(StateFile, text);

        Assert.Throws<InvalidOperationException>(() => Store().Update(s => s with { Parts = [Part("api")] }));

        Assert.Equal(text, File.ReadAllText(StateFile));
    }

    private string StateFile => Path.Combine(_folder, "state.json");

    // a store of its own for every call, like a process of the tool
    private RunStateStore Store() => new(StateFile);

    private RunState Read() => Store().Update(s => s);

    private static RunStateEntry Part(string name)
    {
        return new RunStateEntry(name, PartKind.Service, LaunchMode.Background, StartedBy.Command, 42, new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc), $"{name}.log");
    }
}
