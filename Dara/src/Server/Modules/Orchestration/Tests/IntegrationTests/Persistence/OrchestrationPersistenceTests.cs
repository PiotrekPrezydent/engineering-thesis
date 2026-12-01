using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;
using Dara.Server.Modules.Orchestration.Infrastructure;
using Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns;
using Dara.Server.Modules.Orchestration.Infrastructure.Groups;
using Dara.Server.Modules.Orchestration.Infrastructure.Participants;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.IntegrationTests.Persistence;

// every aggregate is saved in one context and read in a fresh one, like two commands in two scopes
public class OrchestrationPersistenceTests
{
    private readonly string _database = Guid.NewGuid().ToString();

    private static readonly InstallationId Files = new(Guid.NewGuid());

    private static readonly ObjectType Address = new([
        new PropertyDescription("street", new StringType { MaxLength = 50 }, true),
        new PropertyDescription("zip", new StringType { Pattern = "[0-9]{2}-[0-9]{3}" } , false)
    ]);

    private static readonly IReadOnlyList<ToolParameter> SaveFileParameters =
    [
        new("path", "where", new StringType { Pattern = "/.*" }, true, null),
        new("content", "what", new StringType(), true, null),
        new("tags", "labels", new ArrayType(new StringType { IsNullable = true }) { MaxItems = 3 }, false, "[]"),
        new("address", "postal", Address with { IsNullable = true }, false, null)
    ];

    private OrchestrationContext NewContext()
    {
        return new OrchestrationContext(new DbContextOptionsBuilder<OrchestrationContext>().UseInMemoryDatabase(_database).Options);
    }

    private static Participant PhoneWithTools(ToolId saveFileId, ToolId levelId)
    {
        var phone = Participant.Create(new ParticipantId(Guid.NewGuid()), "Bob's phone");
        phone.ReplaceInstallationTools(Files, 3,
        [
            ParticipantTool.Create(saveFileId, Files, "FileTools.SaveFile", "Saves a file", SaveFileParameters, new BooleanType()),
            ParticipantTool.Create(levelId, Files, "Battery.GetLevel", "Battery level", [],
                new IntegerType { Minimum = 0, Maximum = 100 })
        ]);
        return phone;
    }

    [Fact]
    public async Task ParticipantKeepsItsToolsWithTheirTypesAndAppliedVersions()
    {
        var saveFileId = new ToolId(Guid.NewGuid());
        var levelId = new ToolId(Guid.NewGuid());
        var phone = PhoneWithTools(saveFileId, levelId);

        await using (var context = NewContext())
        {
            await new ParticipantRepository(context).AddAsync(phone);
            await context.SaveChangesAsync();
        }

        await using (var context = NewContext())
        {
            var loaded = await new ParticipantRepository(context).GetByIdAsync(phone.Id);

            Assert.Equal("Bob's phone", loaded.Name);
            Assert.Equal(phone.ToToolSnapshots().OrderBy(t => t.Name).Select(Describe),
                loaded.ToToolSnapshots().OrderBy(t => t.Name).Select(Describe));
            Assert.Equal(Json(SaveFileParameters), Json(loaded.Tools.Single(t => t.Id == saveFileId).Parameters));
            Assert.Equal(new IntegerType { Minimum = 0, Maximum = 100 }, loaded.Tools.Single(t => t.Id == levelId).Returns);
            Assert.Equal([new AppliedVersion(Files, 3)], loaded.AppliedVersions);

            // the tool that stays keeps its row, the other one is removed
            loaded.ReplaceInstallationTools(Files, 4,
                [ParticipantTool.Create(saveFileId, Files, "FileTools.SaveFile", "Saves a file, v4", SaveFileParameters, null)]);
            await context.SaveChangesAsync();
        }

        await using (var context = NewContext())
        {
            var loaded = await new ParticipantRepository(context).GetByIdAsync(phone.Id);

            var tool = Assert.Single(loaded.Tools);
            Assert.Equal("Saves a file, v4", tool.Description);
            Assert.Null(tool.Returns);
            Assert.Equal(4, Assert.Single(loaded.AppliedVersions).Version);

            // a function switched on again comes back with the same id, so the removed row must be gone
            loaded.ReplaceInstallationTools(Files, 5,
            [
                ParticipantTool.Create(saveFileId, Files, "FileTools.SaveFile", "Saves a file, v4", SaveFileParameters, null),
                ParticipantTool.Create(levelId, Files, "Battery.GetLevel", "Battery level", [], new IntegerType { Minimum = 0, Maximum = 100 })
            ]);
            await context.SaveChangesAsync();
        }

        await using (var context = NewContext())
        {
            var loaded = await new ParticipantRepository(context).GetByIdAsync(phone.Id);

            Assert.Equal(new[] { levelId, saveFileId }.OrderBy(id => id.Value), loaded.Tools.Select(t => t.Id).OrderBy(id => id.Value));
            Assert.Equal(2, await context.Set<ParticipantTool>().CountAsync());
        }
    }

    [Fact]
    public async Task GroupKeepsItsNameEndpointAndKeyApart()
    {
        var owner = new ParticipantId(Guid.NewGuid());
        var group = Group.CreateDefault(new GroupId(Guid.NewGuid()), "Home", owner);
        group.EditEndpoint(owner, new Uri("http://localhost:11434"));
        group.EditApiKey(owner, "secret");

        await using (var context = NewContext())
        {
            await new GroupRepository(context).AddAsync(group);
            await context.SaveChangesAsync();
        }

        await using (var context = NewContext())
        {
            var loaded = await new GroupRepository(context).GetByIdAsync(group.Id);

            Assert.Equal("Home", loaded.Name);
            Assert.Equal(new Uri("http://localhost:11434"), loaded.AgentSettings.Endpoint);
            Assert.Equal("secret", loaded.ApiKey);
            Assert.Equal([owner], loaded.Participants);
        }
    }

    [Fact]
    public async Task RunKeepsItsFrozenToolsAndThePlanWithStepsAndSources()
    {
        var saveFileId = new ToolId(Guid.NewGuid());
        var levelId = new ToolId(Guid.NewGuid());
        var phone = PhoneWithTools(saveFileId, levelId);
        var group = Group.CreateDefault(new GroupId(Guid.NewGuid()), "Home", phone.Id);
        var run = AgentRun.Start(group.ToSnapshot(), [phone.ToSnapshot()], phone.ToToolSnapshots(), phone.Id, Guid.NewGuid(), "save it");
        ToolCall[] calls =
        [
            new(levelId, []),
            new(saveFileId,
            [
                new ToolCallArgument("path", ArgumentSourceParser.Parse("\"/battery.txt\"")),
                new ToolCallArgument("content", ArgumentSourceParser.Parse("\"level {{result:1}}\"")),
                new ToolCallArgument("tags", ArgumentSourceParser.Parse("[\"a\", null]"))
            ])
        ];
        run.CreatePlan(calls);
        run.ApprovePlan(phone.Id);
        var first = run.Plan!.NextStep!.Id;
        run.SendStep(first);
        run.CompleteStep(first, phone.Id, "87");
        var second = run.Plan.NextStep!.Id;
        run.SendStep(second);

        await using (var context = NewContext())
        {
            await new AgentRunRepository(context).AddAsync(run);
            await context.SaveChangesAsync();
        }

        await using (var context = NewContext())
        {
            var repository = new AgentRunRepository(context);
            var loaded = await repository.GetByIdAsync(run.Id);

            Assert.Equal(AgentRunStatus.Executing, loaded.Status);
            Assert.Equal(run.Settings, loaded.Settings);
            Assert.Equal(run.Tools.Select(Describe), loaded.Tools.Select(Describe));
            Assert.Equal(Json(SaveFileParameters), Json(loaded.Tools.Single(t => t.ToolId == saveFileId).Parameters));
            Assert.Equal(run.Version, loaded.Version);

            var steps = loaded.Plan!.Steps.OrderBy(s => s.Number).ToList();
            Assert.Equal([PlanStepStatus.Completed, PlanStepStatus.Sent], steps.Select(s => s.Status));
            Assert.Equal("87", steps[0].ResultJson);
            Assert.Equal(first, steps[0].Id);
            var sources = steps[1].Call.Arguments.Select(a => a.Source).ToList();
            Assert.Equal(new LiteralSource("\"/battery.txt\""), sources[0]);
            var template = Assert.IsType<TemplateSource>(sources[1]);
            Assert.Equal("level {{result:1}}", template.Text);
            Assert.Equal([1], template.Numbers);
            Assert.Equal(new LiteralSource("[\"a\", null]"), sources[2]);
            Assert.Equal(["\"/battery.txt\"", "\"level 87\"", "[\"a\", null]"], steps[1].SentArguments!.Select(a => a.Json));

            Assert.Equal(run.Id, (await repository.FindByStepIdAsync(second))?.Id);
            Assert.Null(await repository.FindByStepIdAsync(new PlanStepId(Guid.NewGuid())));
            Assert.Equal([run.Id], (await repository.GetWithStepInProgressOfAsync(phone.Id)).Select(r => r.Id));
            Assert.Empty(await repository.GetWithStepInProgressOfAsync(new ParticipantId(Guid.NewGuid())));

            // the step goes on after the reload
            loaded.CompleteStep(second, phone.Id, "true");
            await context.SaveChangesAsync();
        }

        await using (var context = NewContext())
        {
            var loaded = await new AgentRunRepository(context).GetByIdAsync(run.Id);

            Assert.Equal(AgentRunStatus.Completed, loaded.Status);
            Assert.All(loaded.Plan!.Steps, s => Assert.Equal(PlanStepStatus.Completed, s.Status));
        }
    }

    [Fact]
    public async Task OlderVersionOfARunCannotBeSaved()
    {
        var levelId = new ToolId(Guid.NewGuid());
        var phone = PhoneWithTools(new ToolId(Guid.NewGuid()), levelId);
        var group = Group.CreateDefault(new GroupId(Guid.NewGuid()), "Home", phone.Id);
        var run = AgentRun.Start(group.ToSnapshot(), [phone.ToSnapshot()], phone.ToToolSnapshots(), phone.Id, Guid.NewGuid(), "level");
        run.CreatePlan([new ToolCall(levelId, [])]);

        await using (var context = NewContext())
        {
            await new AgentRunRepository(context).AddAsync(run);
            await context.SaveChangesAsync();
        }

        await using var approving = NewContext();
        await using var rejecting = NewContext();
        var first = await new AgentRunRepository(approving).GetByIdAsync(run.Id);
        var second = await new AgentRunRepository(rejecting).GetByIdAsync(run.Id);

        first.ApprovePlan(phone.Id);
        await approving.SaveChangesAsync();
        second.RejectPlan(phone.Id);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => rejecting.SaveChangesAsync());
    }

    // records with lists compare lists by reference, so the tests compare json
    private static string Describe(ParticipantToolSnapshot tool) => JsonColumnExtensions.ToJson(tool);

    private static string Describe(RunTool tool) => JsonColumnExtensions.ToJson(tool);

    private static string Json<T>(T value) => JsonColumnExtensions.ToJson(value);
}
