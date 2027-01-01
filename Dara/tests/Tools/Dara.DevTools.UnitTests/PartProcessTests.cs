using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.UnitTests;

public sealed class PartProcessTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dara-devtools-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    // the part starts one process after another, so one of them starts during the stop; each of them has the log open, and
    // the log can be deleted only when all of them have ended
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StopEndsAProcessThePartStartsDuringTheStop(bool adopted)
    {
        var script = Path.Combine(_folder, "part.cmd");
        var log = Path.Combine(_folder, "part.log");
        await File.WriteAllTextAsync(script, "@for /L %%i in (1,1,100) do @start /b ping -n 10 127.0.0.1", TestContext.Current.CancellationToken);
        var part = PartProcess.Start("part", new PartLaunch(script, [], _folder, LaunchMode.Background), log);
        if (adopted)
            part = PartProcess.Adopt(new RunStateEntry("part", PartKind.Service, part.Mode, StartedBy.Command, part.ProcessId, part.StartedAtUtc, log))!;

        part.Watch();
        while (new FileInfo(log) is not { Exists: true, Length: > 0 })
            await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.True(await part.StopAsync());

        File.Delete(log);
    }
}
