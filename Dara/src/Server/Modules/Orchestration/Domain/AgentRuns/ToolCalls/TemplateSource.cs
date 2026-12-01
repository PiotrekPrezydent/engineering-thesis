namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// text with "{{result:N}}" inside, results are put into the text when the step is sent
public sealed record TemplateSource(string Text, IReadOnlyList<int> Numbers) : ArgumentSource
{
    public override IReadOnlyList<int> CallNumbers => Numbers;
}
