using System.Security.Cryptography;
using System.Text.Json;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Groups.Infrastructure.AgentOwners;
using Dara.Modules.Groups.Infrastructure.AgentRuns;
using Dara.Modules.Groups.Infrastructure.Groups;
using Dara.Modules.Groups.Infrastructure.Members;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Groups;

// every aggregate is saved in one context and read in a fresh one, like two commands in two scopes
public class GroupsPersistenceTests(LocalDbInstance server)
{
    private static readonly InstallationId Files = new(Guid.NewGuid());
    private static readonly UserId Bob = new(Guid.NewGuid());

    private static readonly ObjectType Address = new([
        new PropertyDescription("street", new StringType { MaxLength = 50 }, true),
        new PropertyDescription("zip", new StringType { Pattern = "[0-9]{2}-[0-9]{3}" }, false)
    ]);

    private static readonly IReadOnlyList<ToolParameter> SaveFileParameters =
    [
        new("path", "where", new StringType { Pattern = "/.*" }, true, null),
        new("content", "what", new StringType(), true, null),
        new("tags", "labels", new ArrayType(new StringType { IsNullable = true }) { MaxItems = 3 }, false, "[]"),
        new("address", "postal", Address with { IsNullable = true }, false, null)
    ];

    private static readonly MemberTool SaveFile = new("FileTools.SaveFile", "Saves a file", SaveFileParameters, new BooleanType());
    private static readonly MemberTool GetLevel = new("Battery.GetLevel", "", [], new IntegerType { Minimum = 0, Maximum = 100 });

    private static GroupsContext NewContext(SqlDatabase database) => new(database.Options);

    private static Member Phone(MemberId id)
    {
        var phone = Member.Create(id, Bob, ClientKind.PluginHost, "Bob's phone");
        phone.ReplaceInstallationTools(Files, 1, [SaveFile, GetLevel]);
        return phone;
    }

    [Fact]
    public async Task MemberKeepsTheToolsOfItsInstallationsWithTheirTypes()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Groups);
        var phoneId = new MemberId(Guid.NewGuid());
        await using (var context = NewContext(database))
        {
            await new MemberRepository(context).AddAsync(Phone(phoneId));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var phone = await new MemberRepository(context).GetByIdAsync(phoneId);
            var installation = Assert.Single(phone.Installations);
            Assert.Equal((Files, 1L), (installation.Id, installation.Sequence));
            Assert.Equal(Json(new[] { SaveFile, GetLevel }), Json(installation.Tools));

            // a newer state replaces the list, an older one changes nothing
            Assert.True(phone.ReplaceInstallationTools(Files, 2, [GetLevel]));
            Assert.False(phone.ReplaceInstallationTools(Files, 1, [SaveFile]));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var phone = await new MemberRepository(context).GetByIdAsync(phoneId);
            Assert.Equal(["Battery.GetLevel"], phone.Installations.Single().Tools.Select(t => t.MethodKey));

            // a revoked client keeps no tools
            phone.MarkRevoked(new MemberId(Guid.NewGuid()));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            Assert.Empty((await new MemberRepository(context).GetByIdAsync(phoneId)).Installations);
            Assert.Equal(0, await context.Set<MemberInstallation>().CountAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task AccountKeepsOnlyTheEncryptedKeyAndItsConfiguration()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Groups);
        var protector = new AesGcmSecretProtector(new SecretKeyRing(new SecretProtectionOptions { Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) }));
        AgentConfigurationId configurationId;
        await using (var context = NewContext(database))
        {
            var owner = AgentOwner.Create(Bob);
            var keyId = new ApiKeyId(Guid.NewGuid());
            var key = owner.AddApiKey(keyId, "main", "google", protector.ProtectApiKey(Bob, keyId, "secret-key"));
            configurationId = owner.AddConfiguration("default", "google", "gemini", key.Id, new Uri("http://localhost:11434"), "be short").Id;
            await new AgentOwnerRepository(context).AddAsync(owner);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var owner = (await new AgentOwnerRepository(context).FindByIdAsync(Bob))!;
            var key = Assert.Single(owner.ApiKeys);
            Assert.DoesNotContain("secret-key", key.EncryptedKey.CipherText);
            Assert.Equal("secret-key", protector.UnprotectApiKey(Bob, key.Id, key.EncryptedKey));
            Assert.Equal(new AgentConfigurationSnapshot(Bob, configurationId, key.Id, "google", "gemini", new Uri("http://localhost:11434"), "be short"),
                owner.TakeSnapshot(configurationId));
        }
    }

    [Fact]
    public async Task GroupKeepsItsMembersCodeAndAgentAndIsFoundByMember()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Groups);
        var phoneId = new MemberId(Guid.NewGuid());
        var laptopId = new MemberId(Guid.NewGuid());
        var owner = AgentOwner.Create(Bob);
        var configurationId = owner.AddConfiguration("default", "google", "gemini", null, null, null).Id;
        GroupId groupId;
        await using (var context = NewContext(database))
        {
            var laptop = Member.Create(laptopId, Bob, ClientKind.Basic, "laptop");
            var group = Group.Create(phoneId, "Home", Now);
            group.Join(laptop, group.JoinCode.Value, Now);
            group.ChooseAgent(phoneId, owner, configurationId);
            group.RegenerateJoinCode(phoneId, new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc), Now);
            groupId = group.Id;
            await new GroupRepository(context).AddAsync(group);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var group = await new GroupRepository(context).GetByIdAsync(groupId);
            Assert.Equal([phoneId, laptopId], group.MemberIds);
            Assert.Equal(configurationId, group.AgentConfigurationId);
            Assert.Equal(new DateTime(2030, 1, 1), group.JoinCode.ExpiresAt);
            Assert.Equal(1, await context.Groups.CountAsync(g => g.MemberIds.Contains(laptopId), TestContext.Current.CancellationToken));

            group.Leave(laptopId, Now);
            group.Leave(phoneId, Now.AddMinutes(1));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // the last member was the owner, the group is deleted softly
        await using (var context = NewContext(database))
        {
            await Assert.ThrowsAsync<EntityNotFoundException>(() => new GroupRepository(context).GetByIdAsync(groupId));
            var group = await context.Groups.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal((Now, Now.AddMinutes(1)), (group.CreatedAt, group.DeletedAt!.Value));
        }
    }

    [Fact]
    public async Task RunKeepsItsSnapshotsAndThePlanWithStepsAndSourcesAndItsCallIsSavedApart()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Groups);
        var phoneId = new MemberId(Guid.NewGuid());
        var owner = AgentOwner.Create(Bob);
        var configurationId = owner.AddConfiguration("default", "google", "gemini", null, null, null).Id;
        AgentRunId runId;
        await using (var context = NewContext(database))
        {
            var phone = Phone(phoneId);
            var group = Group.Create(phoneId, "Home", Now);
            group.ChooseAgent(phoneId, owner, configurationId);
            var prompt = group.SendMessage(phone, MessageChannel.Agent, "save my battery level", Now);
            var tools = phone.Installations.SelectMany(i => i.Tools.Select(t => RunTool.From(i.Id, t))).ToList();
            var run = group.StartAgentRun(prompt, phone, owner.TakeSnapshot(configurationId), [new MemberSnapshot(phoneId, Bob, phone.Name, tools)], 0, Now);
            runId = run.Id;
            await new GroupRepository(context).AddAsync(group);
            await context.GroupMessages.AddAsync(prompt, TestContext.Current.CancellationToken);
            await new AgentRunRepository(context).AddAsync(run);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var run = await new AgentRunRepository(context).GetByIdAsync(runId);
            Assert.Equal(Json(SaveFileParameters), Json(run.Group.GetTools().Single(t => t.ToolId.MethodKey == SaveFile.MethodKey).Parameters));
            run.CreatePlan(
            [
                new ToolCall(new ToolId(Files, GetLevel.MethodKey), []),
                new ToolCall(new ToolId(Files, SaveFile.MethodKey),
                [
                    new ToolCallArgument("path", new LiteralSource("\"/battery.txt\"")),
                    new ToolCallArgument("content", new TemplateSource("level {{result:1}}", [1]))
                ])
            ], new TokenUsage(120, 30), Now.AddMinutes(1));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        MemberToolCallId callId;
        await using (var context = NewContext(database))
        {
            var run = await new AgentRunRepository(context).GetByIdAsync(runId);
            Assert.Equal((2, new TokenUsage(120, 30)), (run.Plan!.Steps.Count, run.TokenUsage));
            Assert.Equal(new TemplateSource("level {{result:1}}", [1]).Text,
                Assert.IsType<TemplateSource>(run.Plan.Steps.Single(s => s.Number == 2).Call.Arguments[1].Source).Text);

            // the step goes on after the reload, its call is an aggregate of its own
            run.ApprovePlan(phoneId, Now.AddMinutes(2));
            var call = run.RequestStep(run.Plan.NextStep!.ToolCallId, new Dictionary<MemberToolCallId, string>(), Now.AddMinutes(3))!;
            callId = call.Id;
            await new MemberToolCallRepository(context).AddAsync(call);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var call = await new MemberToolCallRepository(context).GetByIdAsync(callId);
            Assert.True(call.IsWaiting);
            Assert.Equal(new CalledTool(Files, GetLevel.MethodKey, GetLevel.Returns), call.Tool);
            call.Complete(phoneId, [phoneId], true, "87", null, Now.AddMinutes(4));
            (await new AgentRunRepository(context).GetByIdAsync(runId)).Abort("the group was deleted", Now.AddMinutes(5));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = NewContext(database))
        {
            var call = await new MemberToolCallRepository(context).GetByIdAsync(callId);
            Assert.Equal((MemberToolCallStatus.Completed, "87"), (call.Status, call.ResultJson));
            Assert.Equal((Now.AddMinutes(3), Now.AddMinutes(4)), (call.CreatedAt, call.EndedAt!.Value));
            var run = await new AgentRunRepository(context).GetByIdAsync(runId);
            Assert.Equal(PlanStepStatus.Requested, PlanStepStatusOf(run, callId));
            Assert.Equal((Now, Now.AddMinutes(1), Now.AddMinutes(2), Now.AddMinutes(5)),
                (run.StartedAt, run.PlanCreatedAt!.Value, run.DecidedAt!.Value, run.EndedAt!.Value));
        }
    }

    private static PlanStepStatus PlanStepStatusOf(AgentRun run, MemberToolCallId callId)
    {
        return run.Plan!.Steps.Single(s => s.ToolCallId == callId).Status;
    }

    // records with lists compare lists by reference, so the tests compare json
    private static string Json<T>(T value)
    {
        return JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = false });
    }
}
