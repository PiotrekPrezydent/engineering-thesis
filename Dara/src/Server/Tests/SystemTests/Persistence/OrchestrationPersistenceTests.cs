using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;
using Dara.Server.SystemTests.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Server.SystemTests.Persistence;

// the orchestration ef model in the host with every module keeps settings, tools with their types and plans with their
// steps, each save in its own scope like one command; the run version stops stale saves
public class OrchestrationPersistenceTests
{
    private static readonly InstallationId Files = new(Guid.NewGuid());

    private static readonly IReadOnlyList<ToolParameter> ReadFileParameters = [new("path", "where", new StringType { Pattern = "/.*" }, true, null)];

    private static readonly IReadOnlyList<ToolParameter> SaveFileParameters =
    [
        new("path", "where", new StringType(), true, null),
        new("content", "what", new StringType(), true, null),
        new("tags", "labels", new ArrayType(new StringType { Enum = ["a", "b"] }) { IsNullable = true }, false, "[]")
    ];

    [Fact]
    public async Task GroupWithItsAgentSettingsIsStoredAndRead()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var owner = new ParticipantId(Guid.NewGuid());
        var member = new ParticipantId(Guid.NewGuid());
        var groupId = new GroupId(Guid.NewGuid());

        await InScope(host, async services =>
            await services.GetRequiredService<IGroupRepository>().AddAsync(Group.CreateDefault(groupId, "Home", owner)));

        await InScope(host, async services =>
        {
            var group = await services.GetRequiredService<IGroupRepository>().GetByIdAsync(groupId);
            group.AddParticipant(member);
            group.EditPromptMessagePrefix(owner, "!ai");
            group.EditEndpoint(owner, new Uri("http://localhost:11434"));
            group.EditApiKey(owner, "key-from-test");
        });

        await InScope(host, async services =>
        {
            var group = await services.GetRequiredService<IGroupRepository>().GetByIdAsync(groupId);
            Assert.Equal(("Home", owner), (group.Name, group.OwnerId));
            Assert.Equal(new[] { owner, member }, group.Participants);
            Assert.Equal(new GroupAgentSettings("!ai", "", "", new Uri("http://localhost:11434")), group.AgentSettings);
            Assert.Equal("key-from-test", group.ApiKey);
        });
    }

    [Fact]
    public async Task ParticipantToolsAreReplacedAndRead()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var participantId = new ParticipantId(Guid.NewGuid());
        var readFile = Tool("FileTools.ReadFile", ReadFileParameters, new StringType());
        var saveFile = Tool("FileTools.SaveFile", SaveFileParameters, null);
        var ping = Tool("Network.Ping", [], new BooleanType());

        await InScope(host, async services =>
        {
            var participant = Participant.Create(participantId, "Bob's phone");
            participant.ReplaceInstallationTools(Files, 1, [readFile, saveFile]);
            await services.GetRequiredService<IParticipantRepository>().AddAsync(participant);
        });

        // a tool kept, one removed and one added in one save
        await InScope(host, async services =>
        {
            var participant = await services.GetRequiredService<IParticipantRepository>().GetByIdAsync(participantId);
            Assert.True(participant.ReplaceInstallationTools(Files, 2, [Tool(saveFile.Id, "FileTools.SaveFile", SaveFileParameters, null), ping]));
        });

        await InScope(host, async services =>
        {
            var participant = await services.GetRequiredService<IParticipantRepository>().GetByIdAsync(participantId);
            Assert.Equal(new[] { "FileTools.SaveFile", "Network.Ping" }, participant.Tools.Select(t => t.Name).Order());
            var kept = participant.Tools.Single(t => t.Id == saveFile.Id);
            Assert.Equal(["path", "content", "tags"], kept.Parameters.Select(p => p.Name));
            var tags = Assert.IsType<ArrayType>(kept.Parameters[2].Type);
            Assert.True(tags.IsNullable);
            Assert.Equal(["a", "b"], Assert.IsType<StringType>(tags.Items).Enum!);
            Assert.Null(kept.Returns);
            Assert.IsType<BooleanType>(participant.Tools.Single(t => t.Id == ping.Id).Returns);
            Assert.Equal(new AppliedVersion(Files, 2), Assert.Single(participant.AppliedVersions));
            Assert.False(participant.ReplaceInstallationTools(Files, 1, []));
        });
    }

    [Fact]
    public async Task AgentRunWithItsPlanIsStoredAndRead()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var (run, phone, readFile, saveFile) = NewRun();
        run.CreatePlan(
        [
            new ToolCall(readFile.Id, [new ToolCallArgument("path", ArgumentSourceParser.Parse("\"/notes.txt\""))]),
            new ToolCall(saveFile.Id,
            [
                new ToolCallArgument("path", ArgumentSourceParser.Parse("\"/copy.txt\"")),
                new ToolCallArgument("content", ArgumentSourceParser.Parse("\"{{result:1}}\"")),
                new ToolCallArgument("tags", ArgumentSourceParser.Parse("[\"a\"]"))
            ])
        ]);
        run.ApprovePlan(phone);
        var first = run.Plan!.NextStep!.Id;
        run.SendStep(first);

        await InScope(host, async services => await services.GetRequiredService<IAgentRunRepository>().AddAsync(run));

        await InScope(host, async services =>
        {
            var repository = services.GetRequiredService<IAgentRunRepository>();
            var stored = await repository.GetByIdAsync(run.Id);
            Assert.Equal(AgentRunStatus.Executing, stored.Status);
            Assert.Equal(run.Settings, stored.Settings);
            Assert.Equal(run.Tools.Select(t => (t.ToolId, t.Name, t.ParticipantName)), stored.Tools.Select(t => (t.ToolId, t.Name, t.ParticipantName)));
            Assert.Equal(run.Version, stored.Version);

            var steps = stored.Plan!.Steps.OrderBy(s => s.Number).ToList();
            Assert.Equal([PlanStepStatus.Sent, PlanStepStatus.Pending], steps.Select(s => s.Status));
            Assert.Equal(["\"/notes.txt\""], steps[0].SentArguments!.Select(a => a.Json));
            Assert.Equal(new CallResultSource(1), steps[1].Call.Arguments[1].Source);
            Assert.Equal(run.Id, (await repository.FindByStepIdAsync(first))?.Id);
            Assert.Equal([run.Id], (await repository.GetWithStepInProgressOfAsync(phone)).Select(r => r.Id));

            // the plan goes on after the reload
            stored.CompleteStep(first, phone, "\"my notes\"");
        });

        await InScope(host, async services =>
        {
            var stored = await services.GetRequiredService<IAgentRunRepository>().GetByIdAsync(run.Id);
            var steps = stored.Plan!.Steps.OrderBy(s => s.Number).ToList();
            Assert.Equal((PlanStepStatus.Completed, "\"my notes\""), (steps[0].Status, steps[0].ResultJson));
            Assert.Equal(PlanStepStatus.Pending, steps[1].Status);
            Assert.Empty(await services.GetRequiredService<IAgentRunRepository>().GetWithStepInProgressOfAsync(phone));
        });
    }

    [Fact]
    public async Task SecondChangeFromAnOlderCopyOfARunFails()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var (run, phone, readFile, _) = NewRun();
        run.CreatePlan([new ToolCall(readFile.Id, [new ToolCallArgument("path", ArgumentSourceParser.Parse("\"/notes.txt\""))])]);
        await InScope(host, async services => await services.GetRequiredService<IAgentRunRepository>().AddAsync(run));

        await using var first = host.OrchestrationRoot.CreateAsyncScope();
        await using var second = host.OrchestrationRoot.CreateAsyncScope();
        var firstCopy = await first.ServiceProvider.GetRequiredService<IAgentRunRepository>().GetByIdAsync(run.Id);
        var secondCopy = await second.ServiceProvider.GetRequiredService<IAgentRunRepository>().GetByIdAsync(run.Id);

        firstCopy.ApprovePlan(phone);
        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();

        secondCopy.RejectPlan(phone);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            second.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync());

        await InScope(host, async services =>
            Assert.Equal(AgentRunStatus.Executing, (await services.GetRequiredService<IAgentRunRepository>().GetByIdAsync(run.Id)).Status));
    }

    // a run of bob's phone in its own group, with the tools of the phone frozen at the start
    private static (AgentRun Run, ParticipantId Phone, ParticipantTool ReadFile, ParticipantTool SaveFile) NewRun()
    {
        var phone = Participant.Create(new ParticipantId(Guid.NewGuid()), "Bob's phone");
        var readFile = Tool("FileTools.ReadFile", ReadFileParameters, new StringType());
        var saveFile = Tool("FileTools.SaveFile", SaveFileParameters, null);
        phone.ReplaceInstallationTools(Files, 1, [readFile, saveFile]);
        var group = Group.CreateDefault(new GroupId(Guid.NewGuid()), "Home", phone.Id);

        var run = AgentRun.Start(group.ToSnapshot(), [phone.ToSnapshot()], phone.ToToolSnapshots(), phone.Id, Guid.NewGuid(), "copy my notes");
        return (run, phone.Id, readFile, saveFile);
    }

    private static ParticipantTool Tool(string name, IReadOnlyList<ToolParameter> parameters, TypeDescription? returns)
    {
        return Tool(new ToolId(Guid.NewGuid()), name, parameters, returns);
    }

    private static ParticipantTool Tool(ToolId id, string name, IReadOnlyList<ToolParameter> parameters, TypeDescription? returns)
    {
        return ParticipantTool.Create(id, Files, name, $"{name} of the test", parameters, returns);
    }

    private static async Task InScope(ModulesHost host, Func<IServiceProvider, Task> work)
    {
        await using var scope = host.OrchestrationRoot.CreateAsyncScope();
        await work(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
    }
}
