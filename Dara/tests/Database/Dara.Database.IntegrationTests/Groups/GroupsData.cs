using Dara.Database.IntegrationTests.Hosting;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Groups;

// a group with one phone and an agent, the start of most tests of this module
public sealed record Home(Member Phone, AgentOwner Owner, AgentConfigurationId ConfigurationId, Group Group)
{
    private static readonly MemberTool GetLevel = new("Battery.GetLevel", "", [], new IntegerType());

    public static async Task<Home> SaveAsync(SqlModule module, string name = "Home")
    {
        var phone = NewMember("Phone");
        phone.ReplaceInstallationTools(new InstallationId(Guid.NewGuid()), 1, [GetLevel]);
        var owner = AgentOwner.Create(phone.UserId!);
        var configurationId = owner.AddConfiguration("default", "google", "gemini", null, null, null).Id;
        var group = Group.Create(phone.Id, name, Now);
        group.ChooseAgent(phone.Id, owner, configurationId);

        await module.AddAsync(phone, owner, group);
        return new Home(phone, owner, configurationId, group);
    }

    public static Member NewMember(string name, UserId? userId = null) =>
        Member.Create(new MemberId(Guid.NewGuid()), userId ?? new UserId(Guid.NewGuid()), ClientKind.PluginHost, name);

    // a run waiting for its plan, saved with its prompt
    public async Task<AgentRun> SaveRunAsync(SqlModule module, string prompt = "check the battery")
    {
        var (message, run) = NewRun(prompt);
        await module.AddAsync(message, run);
        return run;
    }

    // a run with an approved plan of the given number of calls to the battery
    public async Task<AgentRun> SaveApprovedRunAsync(SqlModule module, int steps)
    {
        var (message, run) = NewRun("check the battery");
        run.CreatePlan(Enumerable.Range(0, steps).Select(_ => new ToolCall(new ToolId(Phone.Installations.Single().Id, GetLevel.MethodKey), [])).ToList(), new TokenUsage(1, 1), Now);
        run.ApprovePlan(Phone.Id, Now);
        await module.AddAsync(message, run);
        return run;
    }

    public (GroupMessage Message, AgentRun Run) NewRun(string prompt)
    {
        var message = Group.SendMessage(Phone, MessageChannel.Agent, prompt, Now);
        var tools = Phone.Installations.SelectMany(i => i.Tools.Select(t => RunTool.From(i.Id, t))).ToList();
        var run = Group.StartAgentRun(message, Phone, Owner.TakeSnapshot(ConfigurationId), [new MemberSnapshot(Phone.Id, Phone.UserId!, Phone.Name, tools)], 0, Now);
        return (message, run);
    }
}
