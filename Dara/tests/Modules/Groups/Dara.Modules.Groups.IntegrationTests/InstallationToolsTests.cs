using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;
using Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;
using Dara.Modules.Groups.Application.Members.Tools;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Plugins.Integration.PluginInstallations;
using Dara.Modules.Plugins.Integration.Tools;
using Dara.Modules.Plugins.Integration.Types;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.IntegrationTests;

// the state of one installation published by plugins becomes the tools of the member of that client
public class InstallationToolsTests
{
    private static InstalledPluginFunctionsChangedIntegrationEvent State(Guid clientId, Guid installationId, long sequence, params ToolDto[] tools)
        => new(Guid.NewGuid(), DateTime.UtcNow, clientId, installationId, sequence, tools);

    private static ToolDto Tool(string methodKey) => new(methodKey, $"{methodKey} description", [], null);

    private static async Task<Member?> ReadAsync(GroupsModuleHost host, Guid clientId)
    {
        var memberId = new MemberId(clientId);
        return await host.ReadAsync(async readModel => await readModel.Query<Member>()
            .Include(m => m.Installations)
            .FirstOrDefaultAsync(m => m.Id == memberId));
    }

    // what the member offers now, from every installation
    private static async Task<List<string>> ToolsAsync(GroupsModuleHost host, Guid clientId)
        => (await ReadAsync(host, clientId))?.Installations.SelectMany(i => i.Tools).Select(t => t.MethodKey).Order(StringComparer.Ordinal).ToList() ?? [];

    [Fact]
    public async Task PublishedStateGivesTheMemberOfTheClientItsTools()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var quality = new ToolParameterDto("quality", "Jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, null);
        var tool = new ToolDto("Camera.TakePhoto", "Takes a photo", [quality], new TypeDto("string", true));

        await host.EventBus.PublishAsync(State(clientId, installationId, 1, tool));
        await Eventually.WaitUntilAsync(async () => (await ToolsAsync(host, clientId)).Count == 1, "the tool reaches the member");

        // the client was not registered here yet, so the member waits for its name
        var member = (await ReadAsync(host, clientId))!;
        Assert.False(member.IsRegistered);
        Assert.Equal("", member.Name);
        var installation = Assert.Single(member.Installations);
        Assert.Equal((new InstallationId(installationId), 1L), (installation.Id, installation.Sequence));
        var parameter = Assert.Single(Assert.Single(installation.Tools).Parameters);
        Assert.Equal(new ToolParameter("quality", "Jpeg quality", new IntegerType { Minimum = 1, Maximum = 100 }, false, null), parameter);
        Assert.Equal(new StringType { IsNullable = true }, installation.Tools[0].Returns);
    }

    // a run needs the account of every member it gives a task to
    [Fact]
    public async Task ToolsOfAClientJoinARunOnlyWhenItsAccountIsKnown()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        host.Connections.Connect(clientId);
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, Guid.NewGuid(), 1, [Tool("Camera.TakePhoto")]));

        Assert.Empty(await ReadForRunAsync());

        await host.ExecuteAsync(new CreateMemberCommand(clientId, Guid.NewGuid(), nameof(ClientKind.PluginHost), "phone"));
        var member = Assert.Single(await ReadForRunAsync());
        Assert.Equal("Camera.TakePhoto", Assert.Single(member.Tools).ToolId.MethodKey);

        Task<IReadOnlyList<MemberSnapshot>> ReadForRunAsync()
            => host.ReadAsync(readModel => new MemberToolsReader(readModel, host.Connections).ForRunAsync([new MemberId(clientId)]));
    }

    // its tools came before its name, the client is told to try again a moment later
    [Fact]
    public async Task ClientWithoutAKnownAccountCannotEnterAGroupYet()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var clientId = Guid.NewGuid();
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, Guid.NewGuid(), 1, [Tool("Camera.TakePhoto")]));

        await Assert.ThrowsAsync<MemberNotYetRegisteredException>(() => scenario.JoinAsync(host, clientId));
        await Assert.ThrowsAsync<MemberNotYetRegisteredException>(() =>
            host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(clientId, "Early")));

        await host.ExecuteAsync(new CreateMemberCommand(clientId, Guid.NewGuid(), nameof(ClientKind.PluginHost), "phone"));
        await scenario.JoinAsync(host, clientId);
        Assert.Equal("phone", (await scenario.GetGroupAsync(host, clientId))!.Members.Single(m => m.MemberId == clientId).Name);
    }

    [Fact]
    public async Task OlderStateChangesNothingAndAnEmptyStateRemovesOnlyItsInstallation()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        var camera = Guid.NewGuid();
        var files = Guid.NewGuid();

        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, camera, 3, [Tool("Camera.TakePhoto")]));
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, files, 1, [Tool("FileTools.SaveFile")]));

        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, camera, 2, [Tool("Camera.Old")]));
        Assert.Equal(["Camera.TakePhoto", "FileTools.SaveFile"], await ToolsAsync(host, clientId));

        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, camera, 4, []));
        Assert.Equal(["FileTools.SaveFile"], await ToolsAsync(host, clientId));

        // the sequence stays after the tools are gone, so a late older state does not bring them back
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(clientId, camera, 3, [Tool("Camera.TakePhoto")]));
        Assert.Equal(["FileTools.SaveFile"], await ToolsAsync(host, clientId));
    }

    [Fact]
    public void MapperReadsEveryKeywordOfAType()
    {
        var type = new TypeDto("Object", false,
            Properties:
            [
                new PropertyDto("tags", new TypeDto("array", false, MinItems: 1, MaxItems: 3,
                    Items: new TypeDto("string", false, Format: "uuid", Pattern: "a.*", MinLength: 1, MaxLength: 5, Enum: ["a", "b"])), true),
                new PropertyDto("ratio", new TypeDto("number", true, Minimum: 0.5m, Maximum: 2m), false),
                new PropertyDto("enabled", new TypeDto("boolean", false), false)
            ],
            AdditionalProperties: new TypeDto("integer", false, Minimum: -1, Maximum: 9));

        var mapped = Assert.IsType<ObjectType>(ToolDtoMapper.ToType(type));

        var tags = Assert.IsType<ArrayType>(mapped.Properties[0].Type);
        Assert.True(mapped.Properties[0].IsRequired);
        Assert.Equal((1, 3), (tags.MinItems, tags.MaxItems));
        var text = Assert.IsType<StringType>(tags.Items);
        Assert.Equal(("uuid", "a.*", 1, 5), (text.Format, text.Pattern, text.MinLength, text.MaxLength));
        Assert.Equal(["a", "b"], text.Enum!);
        Assert.Equal(new NumberType { Minimum = 0.5m, Maximum = 2m, IsNullable = true }, mapped.Properties[1].Type);
        Assert.Equal(new BooleanType(), mapped.Properties[2].Type);
        Assert.Equal(new IntegerType { Minimum = -1, Maximum = 9 }, mapped.AdditionalProperties);
    }
}
