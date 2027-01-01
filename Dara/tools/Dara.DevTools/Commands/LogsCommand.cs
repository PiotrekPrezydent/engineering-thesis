using Dara.DevTools.Logs;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// logs <part> [--lines N] [--follow] [--grep <text>]: the end of the log file of a part through the redactor; a part in
// a window of its own has its output there
public sealed class LogsCommand : DevCommand
{
    public LogsCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "logs";
    public override string Usage => "logs <part> [--lines N] [--follow] [--grep <text>]";
    public override string Summary => "The log of a part, secrets hidden";
    public override IReadOnlyCollection<string> Switches => ["--lines", "--follow", "--grep"];

    public override async Task<int> RunAsync(CommandLine line)
    {
        var name = PartOf(line, "Which log?");
        if (name is null)
            return line.Interactive ? Done : throw new ArgumentException("logs needs a part");

        var entry = Supervisor.Entry(name);
        if (entry is { Mode: LaunchMode.Window })
        {
            Context.Say($"{name} runs in a window of its own, its output is there");
            return Done;
        }

        var file = entry?.LogFile ?? LogFiles.PathOf(Context.Paths, name);
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            return await LogTail.ShowAsync(file, line.Number("--lines", line.Interactive ? 40 : 100), line.Has("--follow"), line.Value("--grep"),
                Context.Redactor, Context.Say, stop.Token);
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
    }
}
