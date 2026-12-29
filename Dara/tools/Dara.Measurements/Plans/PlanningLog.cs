using System.Globalization;
using System.Text.RegularExpressions;
using Dara.Measurements.Common;

namespace Dara.Measurements.Plans;

// how many responses of the model a plan took and how many calls the server sent back to it: only the log of the server
// has these numbers
public sealed partial class PlanningLog(string path)
{
    public async Task<(int Responses, int RejectedCalls)> ReadAsync(Guid agentRunId, CancellationToken cancellationToken)
    {
        // the server logs before it saves the plan, but the line comes through a queue and a pipe
        Match? found = null;
        await Wait.UntilAsync($"line of the run {agentRunId} in {path}", TimeSpan.FromSeconds(30), async () =>
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            found = Line().Matches(await reader.ReadToEndAsync(cancellationToken)).LastOrDefault(m => m.Groups["run"].Value == agentRunId.ToString());
            return found is not null;
        }, cancellationToken);
        return (Number("responses"), Number("rejected"));

        int Number(string name) => int.Parse(found!.Groups[name].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"Planning of run (?<run>[0-9a-f-]{36}) took (?<responses>\d+) response\(s\) of the model, (?<rejected>\d+) call\(s\) sent back")]
    private static partial Regex Line();
}
