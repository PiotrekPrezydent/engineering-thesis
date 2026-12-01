using Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantTools;
using Dara.Server.Modules.Orchestration.Application.Participants.ReplaceInstallationTools;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;
using Dara.Server.Modules.Plugins.Integration;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.IntegrationTests;

// the state of one installation published by plugins becomes the tools of the client participant
public class InstallationToolsTests
{
    private static InstalledPluginFunctionsChangedIntegrationEvent State(Guid clientId, Guid installationId, int version, params ToolDto[] tools)
        => new(Guid.NewGuid(), DateTime.UtcNow, clientId, installationId, version, tools);

    private static ToolDto Tool(string name) => new(Guid.NewGuid(), name, $"{name} description", [], null);

    private static async Task<Participant?> ReadAsync(OrchestrationModuleHost host, Guid clientId)
    {
        return await host.ReadAsync(async readModel => await readModel.Query<Participant>()
            .Include(p => p.Tools)
            .FirstOrDefaultAsync(p => p.Id.Match(clientId)));
    }

    private static async Task<List<ParticipantToolDto>> ToolsAsync(OrchestrationModuleHost host, Guid clientId)
        => await host.QueryAsync<GetParticipantToolsQuery, List<ParticipantToolDto>>(new GetParticipantToolsQuery(clientId));

    [Fact]
    public async Task PublishedStateGivesTheClientParticipantItsTools()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var quality = new ToolParameterDto("quality", "Jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, "80");
        var tool = new ToolDto(Guid.NewGuid(), "Camera.TakePhoto", "Takes a photo", [quality], new TypeDto("string", true));

        await host.EventBus.PublishAsync(State(clientId, installationId, 1, tool));
        await OrchestrationModuleHost.WaitUntilAsync(async () => (await ToolsAsync(host, clientId)).Count == 1, "the tool reaches the participant");

        Assert.Equal([new ParticipantToolDto(tool.FunctionId, installationId, "Camera.TakePhoto", "Takes a photo")], await ToolsAsync(host, clientId));

        // the client was not registered here yet, so the participant waits for its name
        var participant = (await ReadAsync(host, clientId))!;
        Assert.Equal("DEFAULT-NAME", participant.Name);
        var parameter = Assert.Single(Assert.Single(participant.Tools).Parameters);
        Assert.Equal(new ToolParameter("quality", "Jpeg quality", new IntegerType { Minimum = 1, Maximum = 100 }, false, "80"), parameter);
        Assert.Equal(new StringType { IsNullable = true }, participant.Tools[0].Returns);
        Assert.Equal([new AppliedVersion(new InstallationId(installationId), 1)], participant.AppliedVersions);
    }

    [Fact]
    public async Task OlderStateChangesNothingAndAnEmptyStateRemovesOnlyItsInstallation()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        var camera = Guid.NewGuid();
        var files = Guid.NewGuid();

        await host.ExecuteAsync(new ReplaceInstallationToolsCommand(clientId, camera, 3, [Tool("Camera.TakePhoto")]));
        await host.ExecuteAsync(new ReplaceInstallationToolsCommand(clientId, files, 1, [Tool("FileTools.SaveFile")]));

        await host.ExecuteAsync(new ReplaceInstallationToolsCommand(clientId, camera, 2, [Tool("Camera.Old")]));
        Assert.Equal(["Camera.TakePhoto", "FileTools.SaveFile"], (await ToolsAsync(host, clientId)).Select(t => t.Name));

        await host.ExecuteAsync(new ReplaceInstallationToolsCommand(clientId, camera, 4, []));
        Assert.Equal(["FileTools.SaveFile"], (await ToolsAsync(host, clientId)).Select(t => t.Name));

        // the version stays after the tools are gone, so a late older state does not bring them back
        await host.ExecuteAsync(new ReplaceInstallationToolsCommand(clientId, camera, 3, [Tool("Camera.TakePhoto")]));
        Assert.Equal(["FileTools.SaveFile"], (await ToolsAsync(host, clientId)).Select(t => t.Name));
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
