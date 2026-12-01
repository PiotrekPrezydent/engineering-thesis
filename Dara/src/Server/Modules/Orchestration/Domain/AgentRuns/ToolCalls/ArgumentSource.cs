using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// where the value of an argument comes from; results do not exist yet when the plan is made
public abstract record ArgumentSource : IValueObject
{
    // the hierarchy is closed, every kind of source has its record in this folder
    private protected ArgumentSource() { }

    // numbers of calls whose results this argument needs
    public abstract IReadOnlyList<int> CallNumbers { get; }
}
