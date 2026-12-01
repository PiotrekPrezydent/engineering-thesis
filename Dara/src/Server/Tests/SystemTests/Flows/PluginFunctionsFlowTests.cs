using Dara.Server.Modules.Identity.Application.RevokeClient;
using Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantFunctions;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Participants.Functions;
using Dara.Server.Modules.Orchestration.Domain.Participants.Functions.Descriptions;
using Dara.Server.Modules.Plugins.Application.Installations.DisableInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.DisableInstallationFunction;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Server.Modules.Plugins.Application.Installations.UninstallPlugin;
using Dara.Server.SystemTests.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.SystemTests.Flows;

// the functions of installed plugins that are switched on in plugins reach the participant in orchestration
public class PluginFunctionsFlowTests
{
    private const string ListFiles = "Files.ListFiles";
    private const string CreateTextFile = "Files.CreateTextFile";
    private const string Switch = "Lights.Switch";

    [Fact]
    public async Task EnabledFunctionsReachTheParticipantWithFullDescription()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var (userId, clientId) = await CreateClientAsync(host, "plugins-user");

        await host.InstallSampleAsync(userId, clientId, "Files", CreateTextFile, ListFiles);
        await host.InstallSampleAsync(userId, clientId, "Lights", Switch);

        await WaitForFunctionsAsync(host, clientId, [CreateTextFile, ListFiles, Switch]);
        var installed = (await GetInstallationsAsync(host, clientId)).SelectMany(i => i.Functions.Where(f => f.IsEnabled)).Select(f => f.Id).Order();
        Assert.Equal(installed, (await GetFunctionsAsync(host, clientId)).Select(f => f.FunctionId).Order());

        var function = await ModulesHost.ReadAsync(host.OrchestrationRoot, model => model.Query<Function>()
            .SingleAsync(f => f.ParticipantId.Match(clientId) && f.Name == CreateTextFile));
        var description = function.GetDescription();
        Assert.Equal("Creates a text file in the documents folder", description.Description);
        Assert.Equal(["name", "content", "overwrite"], description.Parameters.Select(p => p.Name));
        Assert.Equal([true, true, false], description.Parameters.Select(p => p.Required));
        Assert.Equal("Name of the new file with its extension", description.Parameters[0].Type.Description);
        Assert.Equal((TypeKind.String, 1, 100), (description.Parameters[0].Type.Kind, description.Parameters[0].Type.MinLength, description.Parameters[0].Type.MaxLength));
        Assert.Equal("false", description.Parameters[2].Type.Default);
        Assert.Equal(TypeKind.String, description.Returns!.Kind);
    }

    [Fact]
    public async Task DisabledFunctionDisappearsAndEnabledComesBack()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var (userId, clientId) = await CreateClientAsync(host, "configuring-user");
        var filesId = await host.InstallSampleAsync(userId, clientId, "Files", CreateTextFile, ListFiles);
        await host.InstallSampleAsync(userId, clientId, "Lights", Switch);
        await WaitForFunctionsAsync(host, clientId, [CreateTextFile, ListFiles, Switch]);

        await host.Plugins.ExecuteCommandAsync(new DisableInstallationFunctionCommand(filesId, CreateTextFile));
        await WaitForFunctionsAsync(host, clientId, [ListFiles, Switch]);

        await host.Plugins.ExecuteCommandAsync(new EnableInstallationFunctionCommand(filesId, CreateTextFile));
        await WaitForFunctionsAsync(host, clientId, [CreateTextFile, ListFiles, Switch]);

        await host.Plugins.ExecuteCommandAsync(new DisableInstallationCommand(filesId));
        await WaitForFunctionsAsync(host, clientId, [Switch]);

        await host.Plugins.ExecuteCommandAsync(new EnableInstallationCommand(filesId));
        await WaitForFunctionsAsync(host, clientId, [CreateTextFile, ListFiles, Switch]);
    }

    [Fact]
    public async Task UninstalledPluginLeavesTheParticipant()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var (userId, clientId) = await CreateClientAsync(host, "uninstalling-user");
        await host.InstallSampleAsync(userId, clientId, "Files", ListFiles);
        await host.InstallSampleAsync(userId, clientId, "Lights", Switch);
        await WaitForFunctionsAsync(host, clientId, [ListFiles, Switch]);

        var files = (await GetInstallationsAsync(host, clientId)).Single(i => i.PluginName == "Files");
        await host.Plugins.ExecuteCommandAsync(new UninstallPluginCommand(clientId, files.PluginId));

        await WaitForFunctionsAsync(host, clientId, [Switch]);
    }

    [Fact]
    public async Task RevokedClientLosesItsTools()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var (userId, clientId) = await CreateClientAsync(host, "revoked-user");
        await host.InstallSampleAsync(userId, clientId, "Lights", Switch);
        await WaitForFunctionsAsync(host, clientId, [Switch]);

        await host.ExecuteAsync(new RevokeClientCommand(userId, clientId));

        await WaitForFunctionsAsync(host, clientId, []);
    }

    private static async Task<(Guid UserId, Guid ClientId)> CreateClientAsync(ModulesHost host, string identifier)
    {
        var tokens = await host.CreateClientAsync(identifier);

        await ModulesHost.WaitUntilAsync(() => ModulesHost.ReadAsync(host.OrchestrationRoot,
            model => model.Query<Participant>().AnyAsync(p => p.Id.Match(tokens.ClientId))), "participant of the new client");
        await host.WaitForPluginsOfClientAsync(tokens.UserId, tokens.ClientId);

        return (tokens.UserId, tokens.ClientId);
    }

    private static Task<IReadOnlyList<InstallationDto>> GetInstallationsAsync(ModulesHost host, Guid clientId)
        => host.Plugins.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(clientId));

    private static Task<List<ParticipantFunctionDto>> GetFunctionsAsync(ModulesHost host, Guid clientId)
        => host.Orchestration.ExecuteQueryAsync<GetParticipantFunctionsQuery, List<ParticipantFunctionDto>>(new GetParticipantFunctionsQuery(clientId));

    private static Task WaitForFunctionsAsync(ModulesHost host, Guid clientId, IReadOnlyList<string> names)
        => ModulesHost.WaitUntilAsync(async () => (await GetFunctionsAsync(host, clientId)).Select(f => f.Name).Order().SequenceEqual(names),
            $"participant functions {string.Join(", ", names)}");
}
