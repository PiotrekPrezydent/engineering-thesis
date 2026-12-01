namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// "{{result:N}}" as the whole value, the result of call N as it is
public sealed record CallResultSource(int CallNumber) : ArgumentSource
{
    public override IReadOnlyList<int> CallNumbers => [CallNumber];
}
