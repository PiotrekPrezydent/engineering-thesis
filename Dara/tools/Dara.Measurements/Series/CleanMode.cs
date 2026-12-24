using Dara.Measurements.Common;
using Dara.Measurements.Servers;

namespace Dara.Measurements.Series;

// takes away the databases and the work folder of a series that will not go on; its results stay
public static class CleanMode
{
    public static async Task RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var options = new Options(args, ["--out"], []);
        var definition = SeriesFolder.ReadDefinition(options.Get("--out"));
        await ServerStack.RemoveAsync(SqlServer.FromEnvironment(), definition.Id, cancellationToken);
        Console.WriteLine($"databases and work folder of the series {definition.Id} removed, the results in {options.Get("--out")} stay");
    }
}
