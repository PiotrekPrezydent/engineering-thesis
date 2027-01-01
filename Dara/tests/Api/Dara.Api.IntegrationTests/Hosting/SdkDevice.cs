using System.Collections.Concurrent;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Session;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Notifications;
using Dara.Testing;

namespace Dara.Api.IntegrationTests.Hosting;

// a device that runs the real client library: it connects, downloads its plugins and runs its calls by itself
public sealed class SdkDevice : IAsyncDisposable
{
    // open as long as the client lives
    private const string InstanceLockFile = "instance.lock";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("dara-api-tests-");
    private readonly ConcurrentQueue<DaraClientEvent> _events = new();
    private readonly ManualResetEventSlim _mayRun = new(initialState: true);
    private readonly DaraClient _client;
    private readonly TestHost _host;

    private SdkDevice(TestHost host, string name)
    {
        _host = host;
        Name = name;
        _client = new DaraClient(new DaraClientOptions(host.Http.BaseAddress!, _folder.FullName) { Name = name });
        _client.EventRaised += clientEvent =>
        {
            _events.Enqueue(clientEvent);
            // the library raises this event right before it runs the method, on the thread of the call
            if (clientEvent is ToolCallStarted)
                _mayRun.Wait(Eventually.Timeout * 2);
        };
    }

    public string Name { get; }
    public Guid Id => _client.ClientId!.Value;

    public bool IsSignedIn => _client.IsSignedIn;

    public bool IsConnected => _client.IsConnected;

    public int TimesConnected => _events.OfType<ConnectionChanged>().Count(e => e.State == DaraConnectionState.Connected);

    public int TimesSessionEnded => _events.OfType<SessionEnded>().Count();

    public int TimesDisconnected => _events.OfType<ConnectionChanged>().Count(e => e.State == DaraConnectionState.Disconnected);

    // a new device of the account, registered with a code of its panel
    public static async Task<SdkDevice> RegisterAsync(TestHost host, Account account, string name)
    {
        var device = new SdkDevice(host, name);
        try
        {
            var code = (await account.Panel.PostAsync(ClientRoutes.RegistrationCodes)).Read<ClientCodeResponse>().Code;
            var result = await device._client.RegisterAsync(code, TestContext.Current.CancellationToken);
            Assert.True(result.Succeeded, result.Error);
            return device;
        }
        catch
        {
            await device.DisposeAsync();
            throw;
        }
    }

    // the same client in a new copy of its app on another computer, signed in with a login code of the panel
    public async Task<SdkDevice> SignInOnAnotherComputerAsync(Account account)
    {
        var copy = new SdkDevice(_host, Name);
        var code = (await account.Panel.PostAsync(ClientRoutes.LoginCodes(Id))).Read<ClientCodeResponse>().Code;
        var result = await copy.LoginAsync(code);
        Assert.True(result.Succeeded, result.Error);
        return copy;
    }

    // the same device after a power cut in this moment: a new client with nothing but the files the first one left
    public async Task<SdkDevice> StartAfterPowerCutAsync()
    {
        var device = new SdkDevice(_host, Name);
        foreach (var file in _folder.EnumerateFiles("*", SearchOption.AllDirectories).Where(f => f.Name != InstanceLockFile))
        {
            var copy = Path.Combine(device._folder.FullName, Path.GetRelativePath(_folder.FullName, file.FullName));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            file.CopyTo(copy);
        }

        Assert.True(await device._client.StartAsync(TestContext.Current.CancellationToken));
        return device;
    }

    public Task<SignInResult> RegisterAgainAsync(string code) => _client.RegisterAsync(code, TestContext.Current.CancellationToken);

    public Task<SignInResult> LoginAsync(string code) => _client.LoginAsync(code, TestContext.Current.CancellationToken);

    public Task DisconnectAsync() => _client.DisconnectAsync(TestContext.Current.CancellationToken);

    public Task ConnectAsync() => _client.ConnectAsync(TestContext.Current.CancellationToken);

    // a call starts, but its method waits until the release
    public void HoldCalls() => _mayRun.Reset();

    public void ReleaseCalls() => _mayRun.Set();

    public int TimesStarted(Guid toolCallId) => _events.OfType<ToolCallStarted>().Count(e => e.ToolCallId == toolCallId);

    // the method returned, failed or was stopped
    public Task WaitUntilEndedAsync(Guid toolCallId) =>
        Eventually.WaitUntilAsync(() => _events.OfType<ToolCallEnded>().Any(e => e.ToolCallId == toolCallId), $"the end of the call {toolCallId}");

    // the server told the device about the call
    public bool IsAssigned(Guid toolCallId) =>
        _events.OfType<HubNotificationReceived>().Any(e => e.Payload is ToolCallAssignedNotification call && call.ToolCallId == toolCallId);

    // the release loaded last before the call started
    public Guid ReleaseThatRan(Guid toolCallId) =>
        _events.TakeWhile(e => e is not ToolCallStarted started || started.ToolCallId != toolCallId).OfType<PluginLoaded>().Last().ReleaseId;

    public Task WaitUntilStartedAsync(Guid toolCallId) => Eventually.WaitUntilAsync(() => TimesStarted(toolCallId) > 0, $"the start of the call {toolCallId}");

    public async ValueTask DisposeAsync()
    {
        _mayRun.Set();
        await _client.DisposeAsync();
        _folder.Delete(recursive: true);
    }
}
