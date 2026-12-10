using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.AgentRuns;

// a tool frozen at the start of a run, the member snapshot that holds it says who runs it
public record RunTool(ToolId ToolId, string Description, IReadOnlyList<ToolParameter> Parameters, TypeDescriptor? Returns) : IValueObject
{
    public static RunTool From(InstallationId installationId, MemberTool tool)
    {
        return new RunTool(new ToolId(installationId, tool.MethodKey), tool.Description, tool.Parameters, tool.Returns);
    }
}
