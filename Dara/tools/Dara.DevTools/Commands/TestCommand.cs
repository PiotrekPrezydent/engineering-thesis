using Dara.DevTools.Logs;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// test agent-run: the part agent-tests, the explicit agent run scenarios against real model providers (the one way to
// paid calls of a model); the exit code is the one of the tests, the end of their output is printed
public sealed class TestCommand : DevCommand
{
    public const string AgentRun = "agent-run";

    private const int SummaryLines = 12;

    public TestCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "test";
    public override string Usage => $"test {AgentRun}";
    public override string Summary => "Run the agent run scenarios against real model providers (agent-tests)";

    public override async Task<int> RunAsync(CommandLine line)
    {
        if (!line.Interactive && line.Positional is not [AgentRun])
            throw new ArgumentException($"test knows only {AgentRun}");

        var part = Supervisor.Catalog.Get(PartCatalog.AgentTests);
        var started = await Supervisor.UpAsync([part], OptionsOf(line, null), withDependencies: false);
        var entry = Supervisor.Entry(part.Name);
        if (entry?.LogFile is { } log)
            await LogTail.ShowAsync(log, SummaryLines, follow: false, grep: null, Context.Redactor, Console.Out, CancellationToken.None);

        if (started)
            return Done;

        return entry?.ExitCode is { } code && code > 0 ? code : Failed;
    }
}
