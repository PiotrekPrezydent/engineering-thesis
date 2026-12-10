using Dara.Modules.Groups.Domain.Members.Tools;

namespace Dara.Modules.Groups.Domain.AgentRuns;

// the group as it was when the run started, with only the members that could run something then, each of them once
public record GroupSnapshot(string Name, IReadOnlyList<MemberSnapshot> Members) : IValueObject
{
    // methods, not properties, the snapshot is stored as json
    public IReadOnlyList<RunTool> GetTools()
    {
        return Members.SelectMany(m => m.Tools).ToList();
    }

    // an installation belongs to one client, so a tool has one executor
    public MemberSnapshot GetExecutor(ToolId toolId)
    {
        return Members.Single(m => m.Tools.Any(t => t.ToolId == toolId));
    }
}
