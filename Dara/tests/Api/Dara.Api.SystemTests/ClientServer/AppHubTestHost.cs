using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Api.Common.Authentication;
using Dara.Api.Modules.Orchestration;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients;
using Dara.Modules.Identity.Application.GetClients;
using Dara.Modules.Identity.Application.RegisterUser;
using Dara.Contracts.Auth;
using Dara.Contracts.Clients;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Application;
using Dara.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Modules.Orchestration.Application.Participants.GetParticipantTools;
using Dara.Modules.Orchestration.Domain.Participants;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure.AgentRuns.Generation;
using Dara.Modules.Orchestration.IntegrationTests.Fakes;
using Dara.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Api.SystemTests.Hosting;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Dara.Contracts.StateSnapshots;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ApiProgram = Dara.Api.Program;

namespace Dara.Api.SystemTests.ClientServer;

// the api host of the app on a free loopback port, with a scripted model; clients call http and listen on the hub
// like the cli, the panel of an account calls http with its cookie
public class AppHubTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly List<HubTestClient> _clients = new();
    private readonly string _pluginFiles = Path.Combine(Path.GetTempPath(), "system-tests-plugins-" + Guid.NewGuid().ToString("N"));

    public IdentityCompositionRoot IdentityRoot { get; } = new() { ProcessingOptions = ModulesHost.ProcessingOptions };
    public AuthorizationCompositionRoot AuthorizationRoot { get; } = new() { ProcessingOptions = ModulesHost.ProcessingOptions };
    public GroupsCompositionRoot GroupsRoot { get; } = new() { ProcessingOptions = ModulesHost.ProcessingOptions };
    public PluginsCompositionRoot PluginsRoot { get; }
    public OrchestrationCompositionRoot OrchestrationRoot { get; }

    // no test calls the api of a model provider, every plan comes from this script
    public ScriptedChatClientProvider Model { get; } = new();

    // Dara/seeds/default, copied to the output of the tests by their project
    public static string DefaultSeedFolder { get; } = Path.Combine(AppContext.BaseDirectory, "seeds", "default");

    public string HubUrl { get; private set; } = "";

    // the http api of the host, with the base address of the host; it keeps no cookies: the panel cookie is Secure,
    // so over the http of the tests it is sent by hand (SendAsPanelAsync)
    public HttpClient Http { get; } = new(new SocketsHttpHandler { UseCookies = false });

    // the key of this host only, random per run, never in the repository
    public string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    // keep-alive of the clients and how long they wait for the server; short with a short ClientTimeoutInterval
    public TimeSpan ClientKeepAlive { get; private init; } = Connections.ClientKeepAliveInterval;
    public TimeSpan ClientServerTimeout { get; private init; } = Connections.ClientServerTimeout;

    private AppHubTestHost(TimeSpan? accessTokenLifetime, Action<WebApplication>? mapExtra, int? clientCodePermitsPerMinute, HubTiming? timing,
        TimeSpan? stepAckTimeout, string? seedPassword, string? seedFolder, long? pluginMaxUploadBytes)
    {
        // the hub of the host is the presence of participants and the way of plan steps to the test clients, like in the api
        OrchestrationRoot = new OrchestrationCompositionRoot([Model], new ExecutionPlanGeneratorOptions(TimeoutSeconds: 5))
        {
            ProcessingOptions = ModulesHost.ProcessingOptions,
            ParticipantPresence = new HubParticipantPresence(),
            PlanStepDispatcher = new HubPlanStepDispatcher()
        };
        PluginsRoot = new PluginsCompositionRoot { ProcessingOptions = ModulesHost.ProcessingOptions, FilesOptions = new PluginFilesOptions { Folder = _pluginFiles } };

        // same order as in the api host; without --seed tests see only their own data; a test of the seed gives the
        // password of the seeded accounts and waits longer, hosts of other tests run at the same time
        IModuleCompositionRoot[] roots = [IdentityRoot, AuthorizationRoot, GroupsRoot, PluginsRoot, OrchestrationRoot];
        List<string> args =
        [
            "--urls", "http://127.0.0.1:0", "--Logging:LogLevel:Default", "Warning", "--Jwt:SigningKey", SigningKey
        ];
        if (seedPassword is not null)
            args.AddRange(["--seed", seedFolder ?? DefaultSeedFolder, "--Seed:UserPassword", seedPassword, "--Seed:WaitTimeout", "00:00:30"]);
        if (accessTokenLifetime is { } lifetime)
            args.AddRange(["--Jwt:AccessTokenLifetime", lifetime.ToString("c")]);
        if (timing is { } hub)
        {
            args.AddRange(["--SignalR:KeepAliveInterval", hub.KeepAlive.ToString("c"), "--SignalR:ClientTimeoutInterval", hub.ClientTimeout.ToString("c")]);
            ClientKeepAlive = hub.KeepAlive;
            ClientServerTimeout = hub.ClientTimeout;
        }
        if (clientCodePermitsPerMinute is { } permits)
            args.AddRange(["--Auth:ClientCodePermitsPerMinute", permits.ToString()]);
        if (stepAckTimeout is { } ackTimeout)
            args.AddRange(["--" + PlanStepDispatchOptions.AckTimeoutKey, ackTimeout.TotalSeconds.ToString(CultureInfo.InvariantCulture)]);

        if (pluginMaxUploadBytes is { } maxUpload)
            args.AddRange(["--Plugins:MaxUploadBytes", maxUpload.ToString(CultureInfo.InvariantCulture)]);

        _app = ApiProgram.CreateApplication(args.ToArray(), roots, mapExtra);
    }

    // stepAckTimeout: how long the host waits for the ack of a plan step (Orchestration:StepAckTimeoutSeconds);
    // pluginMaxUploadBytes: the size limit of an uploaded plugin file (Plugins:MaxUploadBytes);
    // seedPassword: the host starts with --seed (seedFolder, by default Dara/seeds/default with the accounts bob and
    // room-101 with this password), the seed is done when this returns
    public static async Task<AppHubTestHost> StartAsync(CancellationToken cancellationToken, TimeSpan? accessTokenLifetime = null,
        Action<WebApplication>? mapExtra = null, int? clientCodePermitsPerMinute = null, HubTiming? timing = null, TimeSpan? stepAckTimeout = null,
        string? seedPassword = null, string? seedFolder = null, long? pluginMaxUploadBytes = null)
    {
        var host = new AppHubTestHost(accessTokenLifetime, mapExtra, clientCodePermitsPerMinute, timing, stepAckTimeout, seedPassword, seedFolder,
            pluginMaxUploadBytes);
        await host._app.StartAsync(cancellationToken);

        // kestrel puts the port it got for port 0 into the addresses
        var baseUrl = host._app.Urls.First();
        host.HubUrl = $"{baseUrl}/{Connections.HubName}";
        host.Http.BaseAddress = new Uri(baseUrl);
        return host;
    }

    // registers an account and one client of it like the app does (a registration code of the panel) and connects
    // the client; ready when every module knows the client, like a client that waits for the seed
    public async Task<HubTestClient> ConnectAsync(string login, CancellationToken cancellationToken, bool silent = false)
    {
        await RegisterAsync(login);
        var tokens = await RegisterClientAsync(login);

        var client = new HubTestClient(HubUrl, Http, login, tokens, ClientKeepAlive, ClientServerTimeout, silent);
        _clients.Add(client);
        await client.StartAsync(cancellationToken);

        await WaitForClientAsync(client.UserId, client.ClientId);

        return client;
    }

    // the panel of the owner creates the group with the owner client, the panel of each member joins it with its
    // code; ready when orchestration has them all
    public async Task<GroupCreatedNotification> CreateGroupAsync(HubTestClient owner, string groupName, params HubTestClient[] members)
    {
        var ownerPanel = await PanelOfAsync(owner);
        await ownerPanel.CreateGroupAsync(groupName, owner.ClientId);
        var group = await owner.Events.WaitForAsync<GroupCreatedNotification>(g => g.Name == groupName, $"group {groupName} created");

        foreach (var member in members)
        {
            var memberPanel = await PanelOfAsync(member);
            await EnsureAsync(await memberPanel.JoinGroupAsync(member.ClientId, group.GroupId, group.JoinCode), $"{member.Identifier} joins {groupName}");
            await member.Events.WaitForAsync<GroupSnapshot>(g => g.GroupId == group.GroupId, $"{member.Identifier} joined {groupName}");
        }

        foreach (var client in members.Prepend(owner))
            await ModulesHost.WaitUntilAsync(async () => await QueryAsync<IOrchestrationModule, GroupAgentSettingsDto?>(module =>
                    module.ExecuteQueryAsync<GetGroupAgentSettingsQuery, GroupAgentSettingsDto?>(new GetGroupAgentSettingsQuery(group.GroupId, client.ClientId))) is not null,
                $"{client.Identifier} in the orchestration group {groupName}");

        return group;
    }

    // another client of the account of the first one (its own registration code from the same panel), connected
    public async Task<HubTestClient> ConnectAnotherClientAsync(HubTestClient first, CancellationToken cancellationToken)
    {
        var tokens = await RegisterClientAsync(first.Identifier);
        var client = new HubTestClient(HubUrl, Http, first.Identifier, tokens, ClientKeepAlive, ClientServerTimeout);
        _clients.Add(client);
        await client.StartAsync(cancellationToken);
        await WaitForClientAsync(client.UserId, client.ClientId);
        return client;
    }

    // a singleton of the host (the presence of the clients, the event bus)
    public T Service<T>() where T : notnull
    {
        return _app.Services.GetRequiredService<T>();
    }

    // the panel of the account of the client (every test client has an account of its own, named by its identifier)
    public async Task<PanelTestClient> PanelOfAsync(HubTestClient client)
    {
        return new PanelTestClient(this, await SignInAccountAsync(client.Identifier));
    }

    // the alias of a tool comes from the participant name, so a plan needs the name and the functions in orchestration
    public async Task WaitForParticipantAsync(Guid clientId, string name, params string[] functionNames)
    {
        await ModulesHost.WaitUntilAsync(() => ModulesHost.ReadAsync(OrchestrationRoot,
            model => model.Query<Participant>().AnyAsync(p => p.Id.Match(clientId) && p.Name == name)), $"participant {name}");

        await ModulesHost.WaitUntilAsync(async () =>
        {
            var functions = await GetParticipantFunctionNamesAsync(clientId);
            return functionNames.All(functions.Contains);
        }, $"functions of {name}");
    }

    // names of the functions orchestration can plan with (the tools of the participant), sorted
    public async Task<IReadOnlyList<string>> GetParticipantFunctionNamesAsync(Guid clientId)
    {
        var tools = await QueryAsync<IOrchestrationModule, List<ParticipantToolDto>>(module =>
            module.ExecuteQueryAsync<GetParticipantToolsQuery, List<ParticipantToolDto>>(new GetParticipantToolsQuery(clientId)));

        return tools.Select(t => t.Name).Order().ToList();
    }

    public async Task<TResult> QueryAsync<TModule, TResult>(Func<TModule, Task<TResult>> query) where TModule : notnull
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TModule>());
    }

    // there is no registration endpoint for accounts: an account without clients, through the module like the seed;
    // the e-mail and the password of every test account follow from the login
    public Task<Guid> RegisterAsync(string login)
    {
        return QueryAsync<IIdentityModule, Guid>(module => module.ExecuteCommandAsync<RegisterUserCommand, Guid>(
            new RegisterUserCommand(login, $"{login}@test.local", ModulesHost.TestPassword)));
    }

    public Task<HttpResponseMessage> LoginAsync(LoginRequest request)
    {
        return Http.PostAsJsonAsync(AuthRoutes.Login, request);
    }

    // the account panel: the value of its session cookie ("dara.account=..."), never connected to the hub
    public async Task<string> SignInAccountAsync(string login)
    {
        var response = await LoginAsync(new LoginRequest(login, ModulesHost.TestPassword));
        await EnsureAsync(response, $"account sign-in of {login}");
        return SessionCookie(response) ?? throw new InvalidOperationException($"account sign-in of {login} set no cookie");
    }

    // the cookie of the answer as the browser sends it back, without its attributes
    public static string? SessionCookie(HttpResponseMessage response)
    {
        return response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Select(c => c.Split(';')[0]).FirstOrDefault(c => c.StartsWith(AccountCookie.CookieName + "=") && c.Length > AccountCookie.CookieName.Length + 1)
            : null;
    }

    // a request of the panel with its cookie
    public async Task<HttpResponseMessage> SendAsPanelAsync(HttpMethod method, string path, string? cookie, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body != null)
            request.Content = JsonContent.Create(body);
        if (cookie != null)
            request.Headers.Add("Cookie", cookie);

        return await Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> RequestRegistrationCodeAsync(string? cookie)
    {
        return SendAsPanelAsync(HttpMethod.Post, AuthRoutes.RegistrationCode, cookie);
    }

    public Task<HttpResponseMessage> RequestLoginCodeAsync(string? cookie, Guid clientId)
    {
        return SendAsPanelAsync(HttpMethod.Post, AuthRoutes.ClientLoginCode(clientId), cookie);
    }

    // the account panel of the client renames it (the name is read-only in the app of the client)
    public async Task RenameClientAsync(HubTestClient client, string name)
    {
        var cookie = await SignInAccountAsync(client.Identifier);
        await EnsureAsync(await SendAsPanelAsync(HttpMethod.Put, ClientRoutes.Name(client.ClientId), cookie, new RenameClientRequest(name)),
            $"rename of {client.Identifier}");
    }

    public Task<HttpResponseMessage> RegisterClientWithCodeAsync(string code, string? type = "Pc", string? name = null)
    {
        return Http.PostAsJsonAsync(AuthRoutes.RegisterClient, new RegisterClientRequest(code, type, name));
    }

    public Task<HttpResponseMessage> ClientLoginAsync(string code)
    {
        return Http.PostAsJsonAsync(AuthRoutes.ClientLogin, new ClientLoginRequest(code));
    }

    // a new client of the account: the panel signs in and creates a registration code, the app registers with it
    public async Task<AuthTokensResponse> RegisterClientAsync(string login, string? type = "Pc", string? name = null)
    {
        var cookie = await SignInAccountAsync(login);

        var codeResponse = await RequestRegistrationCodeAsync(cookie);
        await EnsureAsync(codeResponse, $"registration code of {login}");
        var code = (await codeResponse.Content.ReadFromJsonAsync<ClientCodeResponse>())!;

        var response = await RegisterClientWithCodeAsync(code.Code, type, name);
        await EnsureAsync(response, $"client registration of {login}");
        return (await response.Content.ReadFromJsonAsync<AuthTokensResponse>())!;
    }

    // an existing client signs in again: the panel issues a login code for it and the client signs in with it
    public async Task<AuthTokensResponse> SignInClientAsync(string login, Guid clientId)
    {
        var cookie = await SignInAccountAsync(login);

        var codeResponse = await RequestLoginCodeAsync(cookie, clientId);
        await EnsureAsync(codeResponse, $"login code of {login}");
        var code = (await codeResponse.Content.ReadFromJsonAsync<ClientCodeResponse>())!;

        var response = await ClientLoginAsync(code.Code);
        await EnsureAsync(response, $"client sign-in of {login}");
        return (await response.Content.ReadFromJsonAsync<AuthTokensResponse>())!;
    }

    public static async Task EnsureAsync(HttpResponseMessage response, string what)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{what} failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    // every module knows the account and its client
    public async Task WaitForClientAsync(Guid userId, Guid clientId)
    {
        var clients = await QueryAsync<IIdentityModule, List<ClientDto>>(module =>
            module.ExecuteQueryAsync<GetClientsQuery, List<ClientDto>>(new GetClientsQuery([clientId])));
        Assert.Single(clients);

        await ModulesHost.WaitUntilAsync(() => ModulesHost.ReadAsync(GroupsRoot,
            model => model.Query<Member>().AnyAsync(m => m.Id.Match(clientId))), "groups member of the client");
        await ModulesHost.WaitUntilAsync(() => ModulesHost.ReadAsync(PluginsRoot, async model =>
                await model.Query<CollectionSubscriber>().AnyAsync(s => s.Id == new UserId(userId))
                && await model.Query<ClientPluginRegistry>().AnyAsync(r => r.Id == new ClientId(clientId))),
            "plugins subscriber of the account and registry of the client");
        await ModulesHost.WaitUntilAsync(() => ModulesHost.ReadAsync(OrchestrationRoot,
            model => model.Query<Participant>().AnyAsync(p => p.Id.Match(clientId))), "participant of the client");
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
            await client.DisposeAsync();

        await _app.StopAsync();
        await _app.DisposeAsync();
        Http.Dispose();

        if (Directory.Exists(_pluginFiles))
            Directory.Delete(_pluginFiles, recursive: true);
    }
}

// server keep-alive and ClientTimeoutInterval of a test host; its clients ping with the same keep-alive
public record HubTiming(TimeSpan KeepAlive, TimeSpan ClientTimeout);
