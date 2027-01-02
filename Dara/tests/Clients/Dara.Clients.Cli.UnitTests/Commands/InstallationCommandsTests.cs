using System.Text.Json;
using Dara.Clients.Cli.Commands.Plugins;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.UnitTests;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;
using Dara.Contracts.Types;
using Dara.Testing;

namespace Dara.Clients.Cli.UnitTests.Commands;

// the server takes the whole list of settings, so a command sends back everything it was not asked to change
public sealed class InstallationCommandsTests : IAsyncDisposable
{
    private const string Lock = "RoomComputer.LockScreen";
    private const string Shutdown = "RoomComputer.ScheduleShutdown";

    private static readonly Guid InstallationId = Guid.NewGuid();
    private static readonly InstallationSettingResponse Limit = new(InstallationSettingKinds.FixedParameterValue, Shutdown, "minutes", "5", true, false);
    private static readonly InstallationSettingResponse LockOff = new(InstallationSettingKinds.DisableMethod, Lock, null, null, false, true);

    private readonly TemporaryFolder _folder = new();
    private readonly StringWriter _written = new();
    private readonly LoopbackServer _server;
    private readonly DaraClient _client;
    private InstallationSettingResponse[] _settings = [Limit, LockOff];
    private MethodResponse[]? _installedMethods;

    public InstallationCommandsTests()
    {
        _server = new LoopbackServer(request => request.StartsWith("GET ")
            ? LoopbackServer.Answer("200 OK", JsonSerializer.Serialize(Installation(), JsonSerializerOptions.Web), "Content-Type: application/json\r\n")
            : LoopbackServer.Answer("204 No Content"));
        _client = new DaraClient(new DaraClientOptions(new Uri($"http://127.0.0.1:{_server.Port}/"), _folder.Path));
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _server.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public async Task ChangeOfOneSettingKeepsTheOthersAlsoTheOutdatedOnes()
    {
        await RunAsync("install enable", Lock);
        Assert.Equal([Limit], Saved);

        await RunAsync("install fixed", Lock, "simulate", "true");
        Assert.Equal([Limit, LockOff, Fixed(Lock, "simulate", "true")], Saved);
    }

    [Fact]
    public async Task OutdatedSettingGoesWhenItIsNamed()
    {
        await RunAsync("install unset", Shutdown, "minutes");

        Assert.Equal([LockOff], Saved);
    }

    [Theory]
    [InlineData("install enable", Shutdown)]
    [InlineData("install unset", Lock, "simulate")]
    [InlineData("install disable", "RoomComputer.Sleep")]
    public async Task CommandThatWouldChangeNothingIsRefused(string command, params string[] arguments)
    {
        await Assert.ThrowsAsync<CommandUsageException>(() => RunAsync(command, arguments));

        Assert.Empty(_server.Bodies);
    }

    // the device still runs the old release
    [Fact]
    public async Task MethodOnlyTheRunningReleaseHasCanBeDisabledDuringAnUpdate()
    {
        _settings = [];
        _installedMethods = [Method(Lock), Method("RoomComputer.Sleep")];

        await RunAsync("install disable", "RoomComputer.Sleep");

        Assert.Equal([new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, "RoomComputer.Sleep", null, null)], LastRequest.Settings);
    }

    [Fact]
    public async Task OutdatedSettingSaysWhatItStillDoes()
    {
        _settings = [Limit, Limit with { Kind = InstallationSettingKinds.DefaultParameterValue, ParameterName = "delay" }, LockOff with { IsOutdated = true }];

        await RunAsync("install show");

        var lines = _written.ToString();
        Assert.Contains($"{Shutdown} minutes = 5 (outdated, keeps the method off)", lines);
        Assert.Contains($"{Shutdown} delay = 5 (outdated, not used)", lines);
        Assert.Contains($"{Lock} (outdated, used until the update)", lines);
    }

    private ChangeInstallationSettingsRequest LastRequest =>
        JsonSerializer.Deserialize<ChangeInstallationSettingsRequest>(_server.Bodies[^1], JsonSerializerOptions.Web)!;

    // what the last change sent, as the server would show it
    private IEnumerable<InstallationSettingResponse> Saved => LastRequest.Settings.Select(s =>
        new[] { Limit, LockOff }.SingleOrDefault(known => (known.Kind, known.MethodKey, known.ParameterName, known.ValueJson) == (s.Kind, s.MethodKey, s.ParameterName, s.ValueJson))
        ?? new InstallationSettingResponse(s.Kind, s.MethodKey, s.ParameterName, s.ValueJson, false, true));

    private static InstallationSettingResponse Fixed(string method, string parameter, string json) =>
        new(InstallationSettingKinds.FixedParameterValue, method, parameter, json, false, true);

    private Task RunAsync(string name, params string[] arguments)
    {
        var output = new ConsoleOutput(_written, _written);
        return new InstallationCommands(_client, new PluginPrinter(output), output).Commands.Single(c => c.Name == name)
            .RunAsync(new CommandArguments([InstallationId.ToString(), .. arguments]), TestContext.Current.CancellationToken);
    }

    private InstallationResponse Installation() => new(InstallationId, Guid.NewGuid(), "Room computer", InstallationStatuses.Installed, Guid.NewGuid(),
        null, null, null, false, _settings, [Method(Lock), Method(Shutdown)], _installedMethods);

    private static MethodResponse Method(string key) => new(key, "RoomComputer", key, null,
        [new ParameterResponse("simulate", new TypeDescription(TypeKind.Boolean), false, "true", null, true, true)], null);
}
