using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Cli.Output;

// agent runs: a run with the steps of its plan (number, executor, arguments, status, result or reason), its model and
// tokens, and the next command its status allows
public sealed class AgentRunPrinter(ConsoleOutput output)
{
    public void PrintRun(AgentRunResponse run)
    {
        var failure = run.FailureReason is null ? "" : $" ({run.FailureReason})";
        var lines = new List<string>
        {
            $"agent run {run.AgentRunId} in group {run.GroupId}: {run.Status}{failure}",
            $"  prompt: {run.Prompt}",
            $"  model {run.ProviderName} {run.ModelName}, tokens {run.InputTokens} in, {run.OutputTokens} out"
        };
        foreach (var step in run.Steps)
        {
            var arguments = step.SentArgumentsJson ?? step.ArgumentsJson;
            lines.Add($"  {step.Number}. {step.ExecutorName} {step.MethodKey} {arguments} {step.Status} {step.ResultJson ?? step.FailureReason}"
                .TrimEnd());
        }

        if (NextCommand(run) is { } next)
            lines.Add($"  {next}");

        output.Lines(lines);
    }

    private static string? NextCommand(AgentRunResponse run)
    {
        return run.Status switch
        {
            AgentRunStatuses.AwaitingApproval => $"approve: ap {run.AgentRunId}, reject: rj {run.AgentRunId}",
            AgentRunStatuses.Executing => $"cancel: cr {run.AgentRunId}",
            _ => null
        };
    }
}
