using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.UnitTests;

// a client with the tools of one installation
internal record SampleClient(Member Member)
{
    public MemberId Id => Member.Id;

    // as an agent run takes it
    public MemberSnapshot Snapshot => new(Member.Id, Member.UserId!, Member.Name,
        Member.Installations.SelectMany(i => i.Tools.Select(t => RunTool.From(i.Id, t))).ToList());

    public RunTool Tool(string functionName) => Snapshot.Tools.Single(t => t.ToolId.MethodKey == functionName);
}
