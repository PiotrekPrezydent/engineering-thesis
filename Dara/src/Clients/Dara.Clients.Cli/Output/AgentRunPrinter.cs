using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Cli.Output;

// agent runs: the list, a run with the steps of its plan (number, executor, arguments, status, result or reason), the answer
// (its template before the end), its model and tokens, and the next command its status allows its author; the tool calls
// that wait for this client and one call
public sealed class AgentRunPrinter(ConsoleOutput output)
{
    // the newest first; the cursor reads the older page
    public void PrintRuns(IReadOnlyList<AgentRunSummaryResponse> runs, string? nextCursor, Guid? groupId)
    {
        output.Table("no agent runs", ["agent run", "group", "status", "steps", "started", "prompt"], runs.Select(r =>
            (IReadOnlyList<string?>)[r.AgentRunId.ToString(), r.GroupId.ToString(), r.Status, r.StepCount.ToString(),
                ConsoleOutput.Time(r.StartedAt), r.Prompt]));
        if (nextCursor != null)
            output.Line($"older: runs{(groupId is { } id ? $" --group {id}" : "")} --cursor {nextCursor}");
    }

    public void PrintAssignedCalls(IReadOnlyList<AssignedToolCallResponse> calls)
    {
        output.Table("no tool calls wait for this client", ["tool call", "agent run", "installation", "method", "arguments"],
            calls.Select(c =>
                (IReadOnlyList<string?>)[c.ToolCallId.ToString(), c.AgentRunId.ToString(), c.InstallationId.ToString(), c.MethodKey,
                    c.ArgumentsJson]));
    }

    public void PrintToolCall(ToolCallResponse call)
    {
        var lines = new List<string>
        {
            $"tool call {call.ToolCallId}: {call.Status}",
            $"  executor {call.MemberName} ({call.MemberId})",
            $"  installation {call.InstallationId}, method {call.MethodKey}",
            $"  arguments {call.ArgumentsJson}",
            $"  created {ConsoleOutput.Time(call.CreatedAt)}{(call.EndedAt is { } endedAt ? $", ended {ConsoleOutput.Time(endedAt)}" : "")}",
            $"  agent run {call.AgentRunId}: run show {call.AgentRunId}"
        };
        if (call.ResultJson != null)
            lines.Add($"  result {call.ResultJson}");
        if (call.FailureReason != null)
            lines.Add($"  reason {call.FailureReason}");

        output.Lines(lines);
    }

    // clientId is the reader: only the author decides about the plan, so nobody else gets the commands
    public void PrintRun(AgentRunResponse run, Guid? clientId)
    {
        var failure = run.FailureReason is null ? "" : $" ({run.FailureReason})";
        var lines = new List<string>
        {
            $"agent run {run.AgentRunId} in group {run.GroupId}: {run.Status}{failure}",
            $"  prompt: {run.Prompt}",
            $"  model {run.ProviderName} {run.ModelName}, tokens {Tokens(run)}"
        };
        foreach (var step in run.Steps)
        {
            var arguments = step.SentArgumentsJson ?? step.ArgumentsJson;
            var executor = step.ExecutorIsMine ? $"{step.ExecutorName} (yours)" : step.ExecutorName;
            lines.Add($"  {step.Number}. {executor} {step.MethodKey} {arguments} {step.Status} {step.ResultJson ?? step.FailureReason}".TrimEnd());
        }

        if (run.Answer != null)
            lines.Add($"  answer: {run.Answer}");
        else if (run.AnswerTemplate != null && run.Status is AgentRunStatuses.AwaitingApproval or AgentRunStatuses.Executing)
            lines.Add($"  answer after the last step: {run.AnswerTemplate}");

        if (run.AuthorId == clientId && NextCommand(run) is { } next)
            lines.Add($"  {next}");

        output.Lines(lines);
    }

    // a model always reads something, so two zeros mean that the provider gave no numbers
    private static string Tokens(AgentRunResponse run)
    {
        return run is { InputTokens: 0, OutputTokens: 0 } ? "not reported" : $"{run.InputTokens} in, {run.OutputTokens} out";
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
