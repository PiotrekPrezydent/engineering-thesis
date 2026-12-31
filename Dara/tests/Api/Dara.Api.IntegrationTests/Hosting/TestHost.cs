using System.Security.Cryptography;
using Dara.Api.Extensions;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Identity.Values;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Modules.Plugins.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dara.Api.IntegrationTests.Hosting;

// the api on a free port of this computer with its real routes and middleware (Program.ConfigureApplication) and the
// modules in memory. The composition of the services is a copy of Program.CreateApplicationBuilder, which insists on a
// database; HostCompositionTests compares both, so the copy cannot fall behind
public sealed class TestHost : IAsyncDisposable
{
    public const string Password = "correct horse battery";

    private readonly WebApplication _app;
    private readonly IReadOnlyDictionary<string, string> _settings;
    private readonly TestHost? _previous;

    public HostModules Modules { get; }
    public HttpClient Http { get; }

    private TestHost(WebApplication app, HostModules modules, IReadOnlyDictionary<string, string> settings, TestHost? previous)
    {
        _app = app;
        _settings = settings;
        _previous = previous;
        Modules = modules;
        // the tests send the cookie themselves: it is Secure and this host speaks plain http
        Http = new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.First())
        };
    }

    public IServiceProvider Services => _app.Services;

    // a caller without any session
    public Caller Anonymous => new(Http);

    // a host whose limits of attempts never get in the way of a test; changes are settings of this host only
    public static Task<TestHost> StartAsync(CancellationToken cancellationToken, ScriptModel? model = null,
        IReadOnlyDictionary<string, string>? changes = null)
    {
        var settings = DefaultSettings();
        settings["Auth:ClientCodePermitsPerMinute"] = "100000";
        settings["Auth:JoinCodePermitsPerMinute"] = "100000";
        settings["Auth:PasswordPermitsPerMinute"] = "100000";
        settings["Auth:PasswordPermitsPerMinuteOfAddress"] = "100000";
        settings["Auth:CurrentPasswordPermitsPerMinute"] = "100000";
        settings["Auth:PromptPermitsPerMinute"] = "100000";
        foreach (var (key, value) in changes ?? new Dictionary<string, string>())
            settings[key] = value;
        return StartAsync(HostModules.Create(model), settings, null, cancellationToken);
    }

    // a host with the limits it is delivered with; behind a proxy it takes the address of the caller from the header of the proxy
    public static Task<TestHost> StartWithAttemptLimitsAsync(CancellationToken cancellationToken, bool behindProxy = false)
    {
        var settings = DefaultSettings();
        if (behindProxy)
            settings["ForwardedHeaders:KnownProxies:0"] = "127.0.0.1";
        return StartAsync(HostModules.Create(), settings, null, cancellationToken);
    }

    // stops this host and starts the next one with the same settings and the same state of the modules
    public async Task<TestHost> RestartAsync(CancellationToken cancellationToken)
    {
        await Modules.WaitForEmptyQueuesAsync(cancellationToken);
        await _app.StopAsync(cancellationToken);
        return await StartAsync(Modules.Keep(), _settings, this, cancellationToken);
    }

    private static async Task<TestHost> StartAsync(HostModules modules, IReadOnlyDictionary<string, string> settings, TestHost? previous, CancellationToken cancellationToken)
    {
        var builder = CreateBuilder(settings, modules);
        // the health check of a module is named after the assembly of its root, which is the same one for every kept module
        if (previous is not null)
            builder.Services.PostConfigure<HealthCheckServiceOptions>(o =>
            {
                foreach (var (number, check) in o.Registrations.Index())
                    check.Name = $"module {number}";
            });

        var app = Program.ConfigureApplication(builder.Build());
        await app.StartAsync(cancellationToken);
        return new TestHost(app, modules, settings, previous);
    }

    // every value a developer keeps in .env or in the variables of the process is set here
    public static Dictionary<string, string> DefaultSettings() => new()
    {
        ["contentRoot"] = AppContext.BaseDirectory,
        ["environment"] = "Production",
        ["urls"] = "http://127.0.0.1:0",
        ["Logging:LogLevel:Default"] = "Error",
        ["Logging:LogLevel:Microsoft.AspNetCore"] = "Error",
        ["ConnectionStrings:Dara"] = "",
        ["ConnectionStrings:Identity"] = "",
        ["ConnectionStrings:Groups"] = "",
        ["ConnectionStrings:Plugins"] = "",
        ["ConnectionStrings:Authorization"] = "",
        ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)),
        // a call that waits and the tokens of the shared world live as long as a run of all the tests, also a slow one
        ["Jwt:AccessTokenLifetime"] = "12:00:00",
        ["Modules:Groups:ToolCalls:ResultTimeout"] = "12:00:00",
        ["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        // the tests make many accounts, the real number only slows them down
        ["Modules:Identity:PasswordHashIterations"] = "1000",
        // a message that came too early is tried again at once
        ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
        ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
        ["Modules:Authorization:Messaging:Retry:BaseDelay"] = "00:00:00.010",
        ["Modules:Authorization:Messaging:Retry:MaxDelay"] = "00:00:00.200",
        ["Modules:Plugins:Messaging:Retry:BaseDelay"] = "00:00:00.010",
        ["Modules:Plugins:Messaging:Retry:MaxDelay"] = "00:00:00.200"
    };

    public static WebApplicationBuilder CreateBuilder(IReadOnlyDictionary<string, string> settings, HostModules modules)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = settings.Select(s => $"--{s.Key}={s.Value}").ToArray(),
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });

        builder.AddDaraForwardedHeaders();
        builder.AddPanel();
        builder.AddDaraAuthentication();
        builder.AddDaraAuthorization();
        builder.AddDaraProblems();
        builder.AddDaraRequestBodies();
        builder.Services.AddAntiforgery();

        builder.Services.AddSingleton<IEventBus>(modules.EventBus);
        builder.AddDaraHub(modules.EventBus, modules.Connections);

        var graphBuilder = AuthorizationCompositionRoot.GetBuilder();
        builder.Services
            .AddModule<IIdentityModule>(builder.Configuration, modules.Identity, modules.EventBus, graphBuilder)
            .AddModule<IGroupsModule>(builder.Configuration, modules.Groups, modules.EventBus, graphBuilder)
            .AddModule<IPluginsModule>(builder.Configuration, modules.Plugins, modules.EventBus, graphBuilder)
            .AddModule<IAuthorizationModule>(builder.Configuration, modules.Authorization, modules.EventBus, graphBuilder);

        builder.AddIdentityApi();
        builder.AddGroupsApi();
        builder.AddPluginsApi();

        return builder;
    }

    // a new account, signed in to its panel
    public async Task<Account> RegisterAccountAsync(string login)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IIdentityModule>()
                .ExecuteCommandAsync<RegisterUserCommand, Guid>(new RegisterUserCommand(login, $"{login}@example.test", Password));
        }

        var panel = await SignInPanelAsync(login);
        var client = await panel.GetAsync<ClientResponse>(ClientRoutes.Me);
        await Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        return new Account(client.UserId, login, client.ClientId, panel);
    }

    // one more browser of the account
    public async Task<Caller> SignInPanelAsync(string login, string password = Password)
    {
        var answer = await Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest(login, password));
        answer.ShouldBe(204);
        return Anonymous with { Cookie = answer.SetCookie("dara.account"), FetchSite = "same-origin" };
    }

    // a new device of the account, registered with a code of its panel
    public async Task<Device> RegisterDeviceAsync(Account account, string name, string kind = ClientKinds.PluginHost)
    {
        var code = await account.Panel.PostAsync(ClientRoutes.RegistrationCodes);
        var answer = await Anonymous.PostAsync(AuthRoutes.ClientRegister,
            new RegisterClientRequest(code.Read<ClientCodeResponse>().Code, kind, null, name));
        answer.ShouldBe(200);
        await Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        var tokens = answer.Read<AuthTokensResponse>();
        return new Device(tokens.ClientId, name, tokens, Anonymous with { Token = tokens.AccessToken });
    }

    public async ValueTask DisposeAsync()
    {
        Http.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();

        if (_previous is not null)
        {
            await _previous.DisposeAsync();
            return;
        }

        // the host disposes only a module that some request reached
        await Modules.Identity.DisposeAsync();
        await Modules.Groups.DisposeAsync();
        await Modules.Plugins.DisposeAsync();
        await Modules.Authorization.DisposeAsync();
    }
}
