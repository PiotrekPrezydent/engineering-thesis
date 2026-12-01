namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// a json value written by the model
public sealed record LiteralSource(string Json) : ArgumentSource
{
    public override IReadOnlyList<int> CallNumbers => [];
}
