using Dara.DevTools.Commands;
using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;
using Dara.DevTools.UnitTests.Fakes;

namespace Dara.DevTools.UnitTests;

public sealed class ProcessSupervisorTests : IAsyncLifetime
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dara-devtools-").FullName;
    private readonly List<string> _events = [];
    private readonly StringWriter _said = new();
    private readonly FakePart _migrations;
    private readonly PartContext _context;

    public ProcessSupervisorTests()
    {
        _migrations = new FakePart(PartCatalog.Migrations, PartKind.Job, _events, "files");
        _context = NewCall(
        [
            new FakePart(PartCatalog.Api, PartKind.Service, _events, PartCatalog.Migrations) { HoldsDatabase = true },
            _migrations,
            new FakePart("files", PartKind.Service, _events),
            new FakePart("box", PartKind.Container, _events)
        ]);
    }

    private ProcessSupervisor Supervisor => _context.Supervisor;

    public ValueTask InitializeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await Supervisor.DownAsync(null);
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task PartsStartAfterWhatTheyNeedAndStopBeforeIt()
    {
        Assert.True(await UpAsync(PartCatalog.Api));
        Assert.True(await Supervisor.DownAsync(null));

        Assert.Equal(["start files", "start migrations", "start api", "stop api", "stop files"], _events);
        Assert.Empty(Supervisor.Entries);
    }

    // the api keeps connections to the databases; it comes back as it was, also when the migrations failed
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ApiStopsForTheMigrationsAndRunsAgainWithItsOptions(int exitCode)
    {
        Assert.True(await UpAsync(PartCatalog.Api, LaunchOptions.Default with { Watch = false, StartedBy = StartedBy.Menu }));
        _events.Clear();
        _migrations.ExitCode = exitCode;

        Assert.Equal(exitCode == 0, await UpAsync(PartCatalog.Migrations));

        Assert.Equal(["stop api", "start migrations", "start api without watch"], _events);
        Assert.NotNull(Supervisor.Running(PartCatalog.Api));
        Assert.Equal(StartedBy.Menu, Supervisor.Entry(PartCatalog.Api)!.StartedBy);
    }

    [Fact]
    public async Task PartAfterAFailedOneDoesNotStart()
    {
        _migrations.ExitCode = 1;

        Assert.False(await UpAsync(PartCatalog.Api));

        Assert.Equal(["start files", "start migrations"], _events);
        Assert.NotNull(Supervisor.Running("files"));
    }

    // the command that started the container has ended, the container has not
    [Fact]
    public async Task ClearForgetsWhatEndedButNotAContainer()
    {
        Assert.True(await UpAsync("files"));
        Assert.True(await UpAsync(PartCatalog.Migrations));
        Assert.True(await Supervisor.StartAsync(Supervisor.Catalog.Get("box"), LaunchOptions.Default));

        Supervisor.ClearEnded();

        Assert.Equal(["box", "files"], Supervisor.Entries.Select(e => e.Part).Order());
        await Supervisor.DownAsync(["box"]);
        Assert.Equal("stop box", _events[^1]);
    }

    // another call of the tool finds the process in the state
    [Fact]
    public async Task PartsOfAnEarlierCallAreStoppedByTheNextOne()
    {
        Assert.True(await UpAsync("files"));
        var started = Supervisor.Entry("files")!;

        var next = NewCall(Supervisor.Catalog.All);
        Assert.True(await next.Supervisor.DownAsync(["files"]));

        Supervisor.Refresh();
        Assert.Empty(Supervisor.Entries);
        Assert.False(PartProcess.IsAlive(started));
    }

    [Fact]
    public async Task DownRefusesANameNobodyKnowsAndTakesAStack()
    {
        Assert.True(await UpAsync("files"));
        var down = new DownCommand(_context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => down.RunAsync(CommandLine.Parse(["down", "file"])));
        Assert.NotNull(Supervisor.Running("files"));

        Assert.Equal(DevCommand.Done, await down.RunAsync(CommandLine.Parse(["down", "files"])));
        Assert.Null(Supervisor.Running("files"));
    }

    private Task<bool> UpAsync(string part, LaunchOptions? options = null)
    {
        return Supervisor.UpAsync([Supervisor.Catalog.Get(part)], options ?? LaunchOptions.Default, withDependencies: part != PartCatalog.Migrations);
    }

    // the files .env of this folder do not exist
    private PartContext NewCall(IReadOnlyList<IPart> parts)
    {
        var paths = new DevPaths(_folder);
        var env = EnvFileSet.Read(paths);
        var supervisor = new ProcessSupervisor(new RunStateStore(paths.StateFile), new PartCatalog(parts));
        var context = new PartContext(paths, env, SecretRedactor.From(env), new Prompt(TextReader.Null, _said), supervisor);
        supervisor.Attach(context);
        return context;
    }
}
