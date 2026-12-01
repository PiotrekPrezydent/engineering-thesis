using Dara.Server.Modules.Orchestration.Application.Participants;
using Dara.Server.Modules.Orchestration.Application.Participants.ReplacePluginFunctions;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Plugins.Integration;
using Dara.Shared.Contracts.Functions;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.IntegrationTests;

public class InstalledPluginFunctionsTests
{
    [Fact]
    public async Task PublishedStateGivesTheClientParticipantItsTools()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var functionId = Guid.NewGuid();

        var quality = new ToolParameterDto("quality", "Jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, "80");
        var tool = new ToolDto(functionId, "Camera.TakePhoto", "Takes a photo", [quality], new TypeDto("string", true));
        await host.EventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(
            Guid.NewGuid(), DateTime.UtcNow, clientId, installationId, 1, [tool]));

        await OrchestrationModuleHost.WaitUntilAsync(async () => (await ReadFunctionsAsync(host, clientId)).Count == 1, "the tool reaches the participant");

        var function = Assert.Single(await ReadFunctionsAsync(host, clientId));
        Assert.Equal(functionId, function.Id.Value);
        Assert.Equal(installationId, function.PluginId.Value);

        var expected = FunctionDescriptionMapper.ToDomain(new FunctionDescription("Camera.TakePhoto", "Takes a photo",
            [new PropertyDescription("quality", new Dara.Shared.Contracts.Functions.TypeDescription(TypeKind.Integer, Description: "Jpeg quality", Minimum: 1, Maximum: 100, Default: "80"), false)],
            new Dara.Shared.Contracts.Functions.TypeDescription(TypeKind.String, Nullable: true)));
        var actual = function.GetDescription();
        Assert.Equal((expected.Name, expected.Description, expected.Returns), (actual.Name, actual.Description, actual.Returns));
        Assert.Equal(expected.Parameters, actual.Parameters);
    }

    [Fact]
    public async Task EmptyStateRemovesTheTools()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var clientId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var tool = new ToolDto(Guid.NewGuid(), "Camera.TakePhoto", "", [], null);

        await host.EventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(
            Guid.NewGuid(), DateTime.UtcNow, clientId, installationId, 1, [tool]));
        await OrchestrationModuleHost.WaitUntilAsync(async () => (await ReadFunctionsAsync(host, clientId)).Count == 1, "the tool reaches the participant");

        await host.EventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(
            Guid.NewGuid(), DateTime.UtcNow, clientId, installationId, 2, []));
        await OrchestrationModuleHost.WaitUntilAsync(async () => (await ReadFunctionsAsync(host, clientId)).Count == 0, "the tool is removed");
    }

    [Fact]
    public void MapperReadsEveryKeywordOfAType()
    {
        var type = new TypeDto("Object", false,
            Properties: [new PropertyDto("tags", new TypeDto("array", false, MinItems: 1, MaxItems: 3, Items: new TypeDto("string", false, Format: "uuid", Pattern: "^a", MinLength: 1, MaxLength: 5, Enum: ["a", "b"])), true)],
            AdditionalProperties: new TypeDto("number", true, Minimum: 0.5m, Maximum: 9.5m));

        var mapped = ToolDtoMapper.ToType(type);

        Assert.Equal(TypeKind.Object, mapped.Kind);
        var tags = Assert.Single(mapped.Properties!);
        Assert.True(tags.Required);
        Assert.Equal(TypeKind.Array, tags.Type.Kind);
        Assert.Equal((1, 3), (tags.Type.MinItems, tags.Type.MaxItems));
        var item = tags.Type.Items!;
        Assert.Equal(TypeKind.String, item.Kind);
        Assert.Equal(("uuid", "^a", 1, 5), (item.Format, item.Pattern, item.MinLength, item.MaxLength));
        Assert.Equal(["a", "b"], item.Enum);
        Assert.Equal(TypeKind.Number, mapped.AdditionalProperties!.Kind);
        Assert.True(mapped.AdditionalProperties.Nullable);
        Assert.Equal((0.5m, 9.5m), (mapped.AdditionalProperties.Minimum, mapped.AdditionalProperties.Maximum));
    }

    private static async Task<IReadOnlyList<Domain.Participants.Functions.Function>> ReadFunctionsAsync(OrchestrationModuleHost host, Guid clientId)
    {
        var id = new ParticipantId(clientId);
        return await host.ReadAsync<IReadOnlyList<Domain.Participants.Functions.Function>>(async readModel =>
            await readModel.Query<Domain.Participants.Functions.Function>().Where(f => f.ParticipantId == id).ToListAsync());
    }
}
