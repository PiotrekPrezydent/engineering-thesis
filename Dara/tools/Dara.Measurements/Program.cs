using Dara.Measurements.Analysis;
using Dara.Measurements.Common;
using Dara.Measurements.Hub;
using Dara.Measurements.Plans;
using Dara.Measurements.Series;

// the measurements of the thesis: series of runs with raw results in csv files and the tables made of them, README.md
// says how to start each. Exit code 0 when done, 1 when refused or failed, 2 when stopped with Ctrl+C; after 1 and 2 the
// same command goes on with the series

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stopping.Cancel();
};
Console.OutputEncoding = System.Text.Encoding.UTF8;

var rest = args.Skip(1).ToList();
try
{
    switch (args.FirstOrDefault())
    {
        case "plans":
            await PlansMode.RunAsync(rest, stopping.Token);
            return 0;
        case "hub":
            await HubMode.RunAsync(rest, stopping.Token);
            return 0;
        case "analyze":
            AnalyzeMode.Run(rest);
            return 0;
        case "clean":
            await CleanMode.RunAsync(rest, stopping.Token);
            return 0;
        default:
            throw new Refusal("give a command: plans, hub, analyze or clean; README.md describes them");
    }
}
catch (Refusal refusal)
{
    Console.Error.WriteLine($"refused: {refusal.Message}");
    return 1;
}
catch (OperationCanceledException) when (stopping.IsCancellationRequested)
{
    Console.Error.WriteLine("stopped; the same command goes on with the series");
    return 2;
}
catch (Exception e)
{
    Console.Error.WriteLine($"failed: {e}");
    Console.Error.WriteLine("the finished part of the series is saved; the same command goes on with it");
    return 1;
}
