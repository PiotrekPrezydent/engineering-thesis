using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dara.Clients.Core.Api;
using Dara.Server.SystemTests.Hosting;
using Dara.Shared.Contracts;
using Dara.Shared.Contracts.Auth;
using Dara.Shared.Contracts.Orchestration;
using Dara.Shared.Contracts.Plugins;
using Microsoft.AspNetCore.SignalR.Client;
using TypedSignalR.Client;

namespace Dara.Server.SystemTests.ClientServer;

// one signed-in client built like the cli: commands and queries over http (Api), notifications over the hub with
// a typed receiver; a client token from its session, so a new connection is the same client
public class HubTestClient : IAsyncDisposable
{
    // like the cli: a token that expires sooner is refreshed before a connection
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(1);

    private readonly string _hubUrl;
    private readonly HttpClient _http;
    // one refresh at a time, two refreshes with one token would end the session
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private HubConnection _connection;

    public string Identifier { get; }
    public Guid UserId { get; set; }
    public Guid ClientId { get; }
    public AuthTokensResponse Tokens { get; private set; }
    public DaraApiClient Api { get; }
    public HubConnection Connection => _connection;

    // kept across connections, so a test sees everything the client got
    public RecordingHubClient Events { get; } = new();

    // the answer of the device to a step of a plan (ClientMethods.ExecuteStep); it takes every step unless a test
    // answers otherwise, e.g. with a rejection or an ack that comes too late
    public Func<ExecuteStepRequest, Task<ExecuteStepAck>> StepResponder { get; set; } =
        request => Task.FromResult(new ExecuteStepAck(request.StepId, true, null));

    private readonly Lock _stepsLock = new();
    private readonly List<ExecuteStepRequest> _steps = new();

    // every step the client got, in order, across connections
    public IReadOnlyList<ExecuteStepRequest> Steps
    {
        get
        {
            lock (_stepsLock)
                return _steps.ToList();
        }
    }

    // a silent client sends no keep-alive for an hour and waits as long for the server, so the server takes it for a
    // broken connection after its ClientTimeoutInterval
    private readonly TimeSpan _keepAlive;
    private readonly TimeSpan _serverTimeout;

    public HubTestClient(string hubUrl, HttpClient http, string identifier, AuthTokensResponse tokens, TimeSpan keepAlive, TimeSpan serverTimeout,
        bool silent = false)
    {
        _keepAlive = silent ? TimeSpan.FromHours(1) : keepAlive;
        _serverTimeout = silent ? TimeSpan.FromHours(2) : serverTimeout;
        _hubUrl = hubUrl;
        _http = http;
        Identifier = identifier;
        ClientId = tokens.ClientId;
        Tokens = tokens;
        UserId = tokens.UserId;
        Api = new DaraApiClient(http, GetAccessTokenAsync);
        _connection = BuildConnection();
    }

    // the client library has no plugin runtime yet (TASK-ENG-047), so a test plays the device by hand: the file of the
    // target release by its hash, and the confirmation of an installation
    public Task<HttpResponseMessage> DownloadPluginFileAsync(string hash)
    {
        return SendAsClientAsync(HttpMethod.Get, PluginRoutes.ClientFile(hash), null);
    }

    public Task<HttpResponseMessage> ConfirmPluginAsync(Guid installationId, Guid releaseId, string hash)
    {
        return SendAsClientAsync(HttpMethod.Post, PluginRoutes.ConfirmInstalled(installationId), new ConfirmInstalledRequest(releaseId, hash));
    }

    public Task<HttpResponseMessage> ReportPluginFailureAsync(Guid installationId, Guid releaseId, string reason)
    {
        return SendAsClientAsync(HttpMethod.Post, PluginRoutes.ReportFailure(installationId), new ReportFailureRequest(releaseId, reason));
    }

    public async Task<ExecuteStepRequest> WaitForStepAsync(Func<ExecuteStepRequest, bool> match, string description)
    {
        ExecuteStepRequest? found = null;
        await ModulesHost.WaitUntilAsync(() =>
        {
            found = Steps.FirstOrDefault(match);
            return Task.FromResult(found is not null);
        }, description);

        return found!;
    }

    private async Task<HttpResponseMessage> SendAsClientAsync(HttpMethod method, string path, object? body)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync());
        if (body != null)
            request.Content = JsonContent.Create(body);

        return await _http.SendAsync(request);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _connection.StartAsync(cancellationToken);
    }

    // the renewal of a token (TASK-ENG-032-D08): the new connection opens before the old one closes, so the client
    // never looks offline
    public async Task RenewAsync(CancellationToken cancellationToken)
    {
        var old = _connection;
        var renewed = BuildConnection();
        await renewed.StartAsync(cancellationToken);
        _connection = renewed;
        await old.DisposeAsync();
    }

    // a new connection of the same client, like the cli after a restart
    public async Task ReconnectAsync(CancellationToken cancellationToken)
    {
        await _connection.DisposeAsync();
        _connection = BuildConnection();
        await _connection.StartAsync(cancellationToken);
    }

    public async Task<string?> GetAccessTokenAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            if (Tokens.AccessTokenExpiresAt - DateTime.UtcNow < RefreshMargin)
                await RefreshCoreAsync();

            return Tokens.AccessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task RefreshCoreAsync()
    {
        var response = await _http.PostAsJsonAsync(AuthRoutes.Refresh, new RefreshRequest(Tokens.RefreshToken));
        response.EnsureSuccessStatusCode();
        Tokens = (await response.Content.ReadFromJsonAsync<AuthTokensResponse>())!;
    }

    private HubConnection BuildConnection()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(_hubUrl, options =>
            {
                options.AccessTokenProvider = GetAccessTokenAsync;
            })
            .WithKeepAliveInterval(_keepAlive)
            .WithServerTimeout(_serverTimeout)
            .Build();

        connection.Register<IAppHubClient>(Events);
        // a method with a result, TypedSignalR.Client cannot register it (TASK-ENG-046-A3)
        connection.On<ExecuteStepRequest, ExecuteStepAck>(ClientMethods.ExecuteStep, request =>
        {
            lock (_stepsLock)
                _steps.Add(request);

            return StepResponder(request);
        });

        return connection;
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }
}
