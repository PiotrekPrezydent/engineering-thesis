using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Dara.Clients.Core.Events;
using Dara.Clients.Core.Plugins;
using Dara.Server.Modules.Orchestration.Application;
using Dara.Server.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Server.Modules.Plugins.IntegrationTests;
using Dara.Server.SystemTests.ClientServer;
using Dara.Server.SystemTests.Hosting;
using Dara.Shared.Contracts.Clients;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.Plugins;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Server.SystemTests.Clients;

// the client library (Dara.Clients.Core) against the real api host: it installs the plugins assigned to its device
// (download by hash, sha-256, load, confirmation), keeps them up to date, and runs the steps of approved plans with the
// fixed folder of the device; the plugins are compiled in the test, the samples open a console window on every call
// (TASK-ENG-047-D04), so only the seed test loads them and none of them runs
public class ClientLibraryTests
{
    private const string ApiKey = "client-library-test-key-not-real";
    private const string Read = "Notes.Read";
    private const string Save = "Notes.Save";
    private const string Fail = "Notes.Fail";

    // the tool names the model sees: participant and Class_Method
    private const string LaptopRead = "BobLaptop_Notes_Read";
    private const string LaptopFail = "BobLaptop_Notes_Fail";
    private const string PhoneSave = "BobPhone_Notes_Save";

    private const string CountFunction = """
        [Description("Counts the notes")]
        public int Count([Description("Folder of the notes")] string folder = "") => Directory.GetFiles(folder).Length;
        """;

    [Fact]
    public async Task TheLibraryInstallsThePluginAndRunsTheStepsOfAPlanOnTwoDevices()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await using var phone = await CoreTestClient.RegisterAsync(host, "core-phone", "Bob-Phone", cancellationToken);
        await using var laptop = await CoreTestClient.RegisterAsync(host, "core-laptop", "Bob-Laptop", cancellationToken);
        var notes = Notes("1.0.0");
        await InstallNotesAsync(host, phone, notes, Save);
        var laptopInstallation = await InstallNotesAsync(host, laptop, notes, Read);
        var groupId = await CreateGroupAsync(host, phone, laptop);
        await File.WriteAllTextAsync(Path.Combine(laptop.FilesFolder, "plan.txt"), "buy milk", cancellationToken);
        host.Model.Script(
            Calls((LaptopRead, """{"name":"plan.txt"}""")),
            Calls((PhoneSave, """{"name":"copy.txt","text":"{{result:1}}"}""")),
            Text("Copied."));

        var plan = await ApprovedPlanAsync(phone, groupId, "/prompt copy plan.txt of my laptop to my phone", cancellationToken);
        var ended = await EndOfRunAsync(phone, plan.AgentRunId);

        Assert.Equal(("Completed", null), (ended.Status, ended.FailureReason));
        Assert.Equal("buy milk", await File.ReadAllTextAsync(Path.Combine(phone.FilesFolder, "copy.txt"), cancellationToken));
        var run = (await phone.Client.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!;
        Assert.Equal(["\"buy milk\"", "\"saved copy.txt\""], run.Steps.Select(s => s.ResultJson));
        // the folder is fixed: the model never sees it, each device puts the value of its own installation
        Assert.Equal("""{"name":"copy.txt","text":"buy milk"}""", run.Steps[1].SentArgumentsJson);

        var read = await laptop.WaitForAsync<StepEnded>(e => e.StepId == plan.Steps[0].StepId, "end of the read step");
        Assert.Equal((Read, true, "\"buy milk\"", (string?)null), (read.FunctionName, read.Succeeded, read.ResultJson, read.Error));
        Assert.Equal([plan.Steps[0].StepId], laptop.Received<StepStarted>().Select(s => s.StepId));
        Assert.Equal([plan.Steps[1].StepId], phone.Received<StepStarted>().Select(s => s.StepId));

        // confirmed by the library: the installed release is the target, its file lies in plugins/ under its hash
        var wanted = Assert.Single(await laptop.Client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        Assert.Equal((wanted.ReleaseId, wanted.ReleaseHash), (wanted.InstalledReleaseId, wanted.InstalledReleaseHash));
        Assert.Equal(wanted.ReleaseHash, HashOf(Path.Combine(laptop.PluginsFolder, wanted.ReleaseHash + ".dll")));
        Assert.Contains(laptop.Received<PluginLoaded>(), e => e.InstallationId == laptopInstallation.InstallationId && e.ReleaseId == wanted.ReleaseId);
        Assert.Empty(laptop.Received<PluginFailed>());
    }

    [Fact]
    public async Task AnUpdateIsLoadedAndConfirmedByTheLibraryAndAnUninstallRemovesThePlugin()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await using var laptop = await CoreTestClient.RegisterAsync(host, "core-updated", "Bob-Laptop", cancellationToken);
        var installed = await InstallNotesAsync(host, laptop, Notes("1.0.0"), Read);
        var firstHash = Assert.Single(await laptop.Client.Api.GetCurrentClientPluginsAsync(cancellationToken)).ReleaseHash;
        var panel = await laptop.PanelAsync();

        var upload = await panel.UploadReleaseAsync(installed.PluginId, Notes("2.0.0", CountFunction));
        await AppHubTestHost.EnsureAsync(upload, "second release");
        var releaseId = (await upload.Content.ReadFromJsonAsync<CreatedResponse>(cancellationToken))!.Id;
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, PluginRoutes.UpdateInstallation(laptop.ClientId, installed.InstallationId),
            new UpdateInstallationRequest(releaseId)), "update");

        await WaitForInstallationAsync(panel, laptop, installed.InstallationId, i => i.Status == "Installed" && i.InstalledVersion == "2.0.0", "second release confirmed");
        var updated = await laptop.WaitForInstallationAsync(i => i.InstallationId == installed.InstallationId && i.InstalledReleaseId == releaseId
            && i.State == InstallationLoadState.Loaded, "second release loaded");
        Assert.Equal([Read], updated.Functions);
        var secondHash = Assert.Single(await laptop.Client.Api.GetCurrentClientPluginsAsync(cancellationToken)).ReleaseHash;
        Assert.NotEqual(firstHash, secondHash);
        // the file of the first release goes once no installation needs it
        await ModulesHost.WaitUntilAsync(() => Task.FromResult(!File.Exists(Path.Combine(laptop.PluginsFolder, firstHash + ".dll"))),
            "file of the first release removed", CoreTestClient.Timeout);
        Assert.True(File.Exists(Path.Combine(laptop.PluginsFolder, secondHash + ".dll")));

        await AppHubTestHost.EnsureAsync(await panel.UninstallAsync(laptop.ClientId, installed.PluginId), "uninstall");

        var removed = await laptop.WaitForAsync<PluginRemoved>(e => e.InstallationId == installed.InstallationId, "plugin removed");
        Assert.Equal("Notes", removed.PluginName);
        await ModulesHost.WaitUntilAsync(() => Task.FromResult(laptop.Client.Plugins.Count == 0 && Directory.GetFiles(laptop.PluginsFolder, "*.dll").Length == 0),
            "no plugin and no file left", CoreTestClient.Timeout);
        Assert.Empty(laptop.Received<PluginFailed>());
    }

    [Fact]
    public async Task AStepOfAFunctionSwitchedOffAfterThePlanIsRejectedByTheLibrary()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await using var laptop = await CoreTestClient.RegisterAsync(host, "core-rejecting", "Bob-Laptop", cancellationToken);
        var installed = await InstallNotesAsync(host, laptop, Notes("1.0.0"), Read);
        var groupId = await CreateGroupAsync(host, laptop);
        host.Model.Script(Calls((LaptopRead, """{"name":"plan.txt"}""")), Text("Read."));

        await laptop.Client.Api.SendGroupMessageAsync(groupId, "/prompt read plan.txt of my laptop", cancellationToken);
        var plan = await laptop.WaitForAsync<ExecutionPlanCreatedNotification>(n => n.GroupId == groupId, "plan at the author");
        // the owner switches the function off while the plan waits; the server still sends the step, the device refuses it
        var panel = await laptop.PanelAsync();
        await AppHubTestHost.EnsureAsync(await panel.DisableFunctionAsync(laptop.ClientId, installed.InstallationId, Read), "function switched off");
        await laptop.WaitForInstallationAsync(i => i.InstallationId == installed.InstallationId && !i.Functions.Contains(Read), "function gone from the client");
        await laptop.Client.Api.ApproveExecutionPlanAsync(plan.AgentRunId, cancellationToken);

        var ended = await EndOfRunAsync(laptop, plan.AgentRunId);
        Assert.Equal("Failed", ended.Status);
        Assert.Equal($"step 1 ({Read}) Failed: the client rejected the step: {Read} is not available on this client (switched off, removed or unknown)",
            ended.FailureReason);
        var rejected = Assert.Single(laptop.Received<StepRejected>());
        Assert.Equal((plan.Steps[0].StepId, Read), (rejected.StepId, rejected.FunctionName));
        Assert.Empty(laptop.Received<StepStarted>());
    }

    [Fact]
    public async Task AnExceptionOfTheFunctionFailsTheStepAndTheRun()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await using var laptop = await CoreTestClient.RegisterAsync(host, "core-failing", "Bob-Laptop", cancellationToken);
        await InstallNotesAsync(host, laptop, Notes("1.0.0"), Fail);
        var groupId = await CreateGroupAsync(host, laptop);
        host.Model.Script(Calls((LaptopFail, """{"reason":"disk full"}""")), Text("Failed."));

        var plan = await ApprovedPlanAsync(laptop, groupId, "/prompt fill the disk of my laptop", cancellationToken);
        var ended = await EndOfRunAsync(laptop, plan.AgentRunId);

        Assert.Equal("Failed", ended.Status);
        Assert.StartsWith($"step 1 ({Fail}) Failed: ", ended.FailureReason);
        Assert.Contains("disk full", ended.FailureReason);
        var step = await laptop.WaitForAsync<StepEnded>(e => e.StepId == plan.Steps[0].StepId, "end of the failing step");
        Assert.False(step.Succeeded);
        Assert.Contains("disk full", step.Error);
        Assert.Equal("Failed", (await laptop.Client.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!.Steps[0].Status);
    }

    [Fact]
    public async Task ARestartedClientGoesOnFromItsStateAndReplacesADamagedPluginFile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await using var laptop = await CoreTestClient.RegisterAsync(host, "core-restarted", "Bob-Laptop", cancellationToken);
        var installed = await InstallNotesAsync(host, laptop, Notes("1.0.0"), Read);
        var groupId = await CreateGroupAsync(host, laptop);
        var clientId = laptop.ClientId;
        var hash = Assert.Single(await laptop.Client.Api.GetCurrentClientPluginsAsync(cancellationToken)).ReleaseHash;
        var file = Path.Combine(laptop.PluginsFolder, hash + ".dll");

        // closed, the file damaged on the disk, started again: the session comes from state.json (a refreshed token)
        await laptop.RestartAsync(cancellationToken, whileStopped: () => File.WriteAllBytes(file, [1, 2, 3]));

        Assert.Equal(clientId, laptop.ClientId);
        var loaded = await laptop.WaitForAsync<PluginLoaded>(e => e.InstallationId == installed.InstallationId, "plugin loaded after the restart");
        Assert.Equal([Read], loaded.Functions);
        Assert.Equal(hash, HashOf(file));
        Assert.Empty(laptop.Received<PluginFailed>());

        await File.WriteAllTextAsync(Path.Combine(laptop.FilesFolder, "plan.txt"), "after the restart", cancellationToken);
        await host.WaitForParticipantAsync(laptop.ClientId, "Bob-Laptop", Read);
        host.Model.Script(Calls((LaptopRead, """{"name":"plan.txt"}""")), Text("Read."));
        var plan = await ApprovedPlanAsync(laptop, groupId, "/prompt read plan.txt of my laptop", cancellationToken);
        var ended = await EndOfRunAsync(laptop, plan.AgentRunId);

        Assert.Equal(("Completed", null), (ended.Status, ended.FailureReason));
        Assert.Equal("\"after the restart\"", (await laptop.Client.Api.GetAgentRunAsync(plan.AgentRunId, cancellationToken))!.Steps[0].ResultJson);
    }

    [Fact]
    public async Task SeededPluginsAreSwitchedOnOnlyAfterTheDeviceConfirmsThem()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var password = "seed-" + Guid.NewGuid().ToString("N");
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, seedPassword: password);
        var signIn = await host.LoginAsync(new Dara.Shared.Contracts.Auth.LoginRequest("bob", password));
        await AppHubTestHost.EnsureAsync(signIn, "sign-in of bob");
        var panel = new PanelTestClient(host, AppHubTestHost.SessionCookie(signIn)!);
        var clients = (await (await panel.SendAsync(HttpMethod.Get, ClientRoutes.AccountClients)).Content
            .ReadFromJsonAsync<List<AccountClientSnapshot>>(cancellationToken))!;
        var laptopId = clients.Single(c => c.Name == "Bob-Laptop").ClientId;
        var phoneId = clients.Single(c => c.Name == "Bob-Phone").ClientId;

        // the seed assigns the plugins and confirms nothing for the device
        var seeded = await panel.ReadInstallationsAsync(laptopId);
        Assert.Equal(["Files", "Music"], seeded.Select(i => i.PluginName).Order());
        Assert.All(seeded, i => Assert.Equal(("Pending", false), (i.Status, i.IsEnabled)));
        Assert.Empty(await host.GetParticipantFunctionNamesAsync(laptopId));

        await using var laptop = await CoreTestClient.SignInAsync(host, "bob", password, laptopId, cancellationToken);

        await ModulesHost.WaitUntilAsync(async () => (await panel.ReadInstallationsAsync(laptopId))
                .All(i => i.Status == "Installed" && i.IsEnabled && i.Functions.All(f => f.IsEnabled)),
            "seeded installations confirmed by the device and switched on", CoreTestClient.Timeout);
        await host.WaitForParticipantAsync(laptopId, "Bob-Laptop", "Files.CreateTextFile", "Files.ReadTextFile", "Files.ListFiles", "Files.DeleteFile");
        var files = (await panel.ReadInstallationsAsync(laptopId)).Single(i => i.PluginName == "Files");
        Assert.Equal(("Folder", "\"Bob-Laptop\""), files.Variables.Select(v => (v.Key, v.ValueJson)).Single());
        var loaded = await laptop.WaitForInstallationAsync(i => i.PluginName == "Files" && i.IsEnabled && i.Functions.Count == 4, "Files switched on");
        Assert.Equal(InstallationLoadState.Loaded, loaded.State);
        var wanted = (await laptop.Client.Api.GetCurrentClientPluginsAsync(cancellationToken)).Single(p => p.PluginName == "Files");
        Assert.All(wanted.Functions, f => Assert.Equal(("folder", "Folder", "Fixed"), f.Bindings.Select(b => (b.ParameterName, b.VariableKey, b.Mode)).Single()));
        // a device that never connected keeps its plugins pending
        Assert.All(await panel.ReadInstallationsAsync(phoneId), i => Assert.Equal(("Pending", false), (i.Status, i.IsEnabled)));
    }

    // a small plugin of notes in one folder; a different version makes a different file
    private static byte[] Notes(string version, string extra = "")
    {
        return TestAssemblies.Compile($$"""
            using System;
            using System.ComponentModel;
            using System.IO;
            [assembly: System.Reflection.AssemblyInformationalVersion("{{version}}")]
            namespace Sample.Notes;
            public class Notes
            {
                [Description("Writes a note")]
                public string Save([Description("Name of the note")] string name, [Description("Text of the note")] string text,
                    [Description("Folder of the notes")] string folder = "")
                {
                    File.WriteAllText(Path.Combine(folder, name), text);
                    return "saved " + name;
                }

                [Description("Reads a note")]
                public string Read([Description("Name of the note")] string name, [Description("Folder of the notes")] string folder = "")
                    => File.ReadAllText(Path.Combine(folder, name));

                [Description("Fails with the reason")]
                public string Fail([Description("Why it fails")] string reason) => throw new InvalidOperationException(reason);

                {{extra}}
            }
            """, "Sample.Notes");
    }

    private sealed record Installed(Guid PluginId, Guid InstallationId);

    // the account adds the plugin to its collection, binds the folder as fixed, installs it on the device with the folder
    // of the device, waits until the library confirmed it, then switches it and the functions on
    private static async Task<Installed> InstallNotesAsync(AppHubTestHost host, CoreTestClient device, byte[] file, params string[] functions)
    {
        var panel = await device.PanelAsync();
        var pluginId = await panel.AddPluginAsync(await panel.CreateCollectionAsync("Notes"), "Notes", file);

        var variable = await panel.SendAsync(HttpMethod.Post, PluginRoutes.Variables(pluginId), new DefineVariableRequest("Folder", "string", false, "\"\""));
        await AppHubTestHost.EnsureAsync(variable, "folder variable");
        var variableId = (await variable.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
        foreach (var function in new[] { Save, Read })
            await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Put, PluginRoutes.ParameterBinding(pluginId, function, "folder"),
                new BindParameterRequest(variableId, "Fixed")), $"folder of {function} bound");

        var install = await panel.InstallAsync(device.ClientId, pluginId);
        await AppHubTestHost.EnsureAsync(install, $"install on {device.Login}");
        var installationId = (await install.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Put, PluginRoutes.InstallationVariable(device.ClientId, installationId, variableId),
            new VariableValueRequest(JsonSerializer.Serialize(device.FilesFolder))), "folder of the device");

        await WaitForInstallationAsync(panel, device, installationId, i => i.Status == "Installed", "confirmed by the library");
        await AppHubTestHost.EnsureAsync(await panel.EnableInstallationAsync(device.ClientId, installationId), "plugin switched on");
        foreach (var function in functions)
            await AppHubTestHost.EnsureAsync(await panel.EnableFunctionAsync(device.ClientId, installationId, function), $"{function} switched on");

        await device.WaitForInstallationAsync(i => i.InstallationId == installationId && i.IsEnabled && i.State == InstallationLoadState.Loaded
            && functions.All(i.Functions.Contains), "functions switched on");
        await host.WaitForParticipantAsync(device.ClientId, device.Name!, functions);
        return new Installed(pluginId, installationId);
    }

    private static async Task WaitForInstallationAsync(PanelTestClient panel, CoreTestClient device, Guid installationId,
        Func<InstallationResponse, bool> match, string description)
    {
        await ModulesHost.WaitUntilAsync(async () => (await panel.ReadInstallationsAsync(device.ClientId)).Any(i => i.Id == installationId && match(i)),
            $"installation of {device.Login} {description}", CoreTestClient.Timeout);
    }

    // a group of the devices with the scripted model; ready when orchestration has every member and its tools
    private static async Task<Guid> CreateGroupAsync(AppHubTestHost host, CoreTestClient owner, params CoreTestClient[] members)
    {
        var ownerPanel = await owner.PanelAsync();
        var group = await ownerPanel.CreateGroupAsync("devices", owner.ClientId);
        foreach (var member in members)
        {
            var memberPanel = await member.PanelAsync();
            await AppHubTestHost.EnsureAsync(await memberPanel.JoinGroupAsync(member.ClientId, group.GroupId, group.JoinCode), $"{member.Login} joins");
        }

        foreach (var client in members.Prepend(owner))
            await ModulesHost.WaitUntilAsync(async () => await host.QueryAsync<IOrchestrationModule, GroupAgentSettingsDto?>(module =>
                    module.ExecuteQueryAsync<GetGroupAgentSettingsQuery, GroupAgentSettingsDto?>(new GetGroupAgentSettingsQuery(group.GroupId, client.ClientId))) is not null,
                $"{client.Login} in the orchestration group", CoreTestClient.Timeout);

        await ownerPanel.SetModelAsync(group.GroupId, "google", "gemini-test", ApiKey);
        return group.GroupId;
    }

    // the author sends the prompt and approves the plan the scripted model made
    private static async Task<ExecutionPlanCreatedNotification> ApprovedPlanAsync(CoreTestClient author, Guid groupId, string prompt,
        CancellationToken cancellationToken)
    {
        await author.Client.Api.SendGroupMessageAsync(groupId, prompt, cancellationToken);
        var plan = await author.WaitForAsync<ExecutionPlanCreatedNotification>(n => n.GroupId == groupId, "plan at the author");
        await author.Client.Api.ApproveExecutionPlanAsync(plan.AgentRunId, cancellationToken);
        return plan;
    }

    private static Task<AgentRunEndedNotification> EndOfRunAsync(CoreTestClient author, Guid agentRunId)
    {
        return author.WaitForAsync<AgentRunEndedNotification>(n => n.AgentRunId == agentRunId, $"end of agent run {agentRunId}");
    }

    private static string HashOf(string path)
    {
        return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    }
}
