using System.Reflection;
using Dara.Api.Common.Authentication;
using Dara.Api.Common.Authorization;
using Dara.Api.Common.Endpoints;
using Dara.Api.Common.Diagnostics;
using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Api.Common.Presence;
using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Authorization;
using Dara.Api.Modules.Groups;
using Dara.Api.Modules.Identity;
using Dara.Api.Modules.Orchestration;
using Dara.Api.Modules.Plugins;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure.AgentRuns.Generation;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Api.Common.Configuration;
using Dara.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api;

// the host: Common/ holds what every module shares (authentication, the hub, hub notifications, the seed engine), each
// folder in Modules/ what the host adds for one module (http endpoints, hub notifications, seed types, mapping to
// the contract) behind its Add<Module>Api and Map<Module>Api
public class Program
{
    public static async Task Main(string[] args)
    {
        // values of .env become environment variables, so the configuration below reads them
        DotEnv.Load(Path.Combine(AppContext.BaseDirectory, ".env"));

        var modulesRoots = new IModuleCompositionRoot[]
        {
            new IdentityCompositionRoot(),
            new AuthorizationCompositionRoot(),
            new GroupsCompositionRoot(),
            new PluginsCompositionRoot(),
            // the hub of the host is the presence of participants and the way of plan steps to clients
            new OrchestrationCompositionRoot(ChatClientProviders(), new ExecutionPlanGeneratorOptions()) { ParticipantPresence = new HubParticipantPresence(), PlanStepDispatcher = new HubPlanStepDispatcher() }
        };

        WebApplication app;
        try
        {
            app = CreateApplication(args, modulesRoots);
        }
        catch (SeedValidationException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message);
            Environment.ExitCode = 1;
            return;
        }

        try
        {
            await app.RunAsync();
        }
        catch (SeedException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message);
            Environment.ExitCode = 1;
        }
    }

    // google only; the offline dev provider (a plan without a model) only in the Development environment
    private static IReadOnlyList<IChatClientProvider> ChatClientProviders()
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        return string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase)
            ? [new GoogleChatClientProvider(), new DevChatClientProvider()]
            : [new GoogleChatClientProvider()];
    }

    // modules build their containers before the host, so tests pass their own roots here (e.g. a scripted model provider);
    // mapExtra maps endpoints of a test host (e.g. probes of the authorization policies); configureServices runs after the
    // registrations of the host, so a test replaces a service of the host; with --seed <folder> the folder is checked
    // here and a SeedValidationException lists its errors before the host starts
    public static WebApplication CreateApplication(string[] args, IReadOnlyList<IModuleCompositionRoot> modulesRoots, Action<WebApplication>? mapExtra = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            // tests run from their own assembly; the static web assets manifests carry the name of this host
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });
        // the files of the panel from the build output outside development (the test host); Development does it alone
        // and a published app has no runtime manifest, so this does nothing there
        if (!builder.Environment.IsDevelopment())
            builder.WebHost.UseStaticWebAssets();

        var timing = SignalRTimingOptions.Read(builder.Configuration);
        builder.Services.AddSignalR(options =>
        {
            options.KeepAliveInterval = timing.KeepAliveInterval;
            options.ClientTimeoutInterval = timing.ClientTimeoutInterval;
            // the app hub has no methods, the filter checks marked methods of any other hub (tests)
            options.AddFilter<AuthorizationHubFilter>();
        });
        builder.Services.AddSingleton<ClientPresenceTracker>();
        builder.Services.AddSingleton<IClientPresence>(sp => sp.GetRequiredService<ClientPresenceTracker>());

        builder.AddDaraAuthentication();
        // minimal api checks the token only on endpoints that bind a form (the panel, TASK-ENG-036);
        // json endpoints of the panel are covered by the SameSite=Strict cookie
        builder.Services.AddAntiforgery();
        builder.Services.AddProblemDetails();

        // one bus per host, so several hosts in one process (tests) do not share events
        var eventBus = new InMemoryEventBus();
        builder.Services.AddHubNotifications(Assembly.GetExecutingAssembly(), eventBus);

        builder.Services.AddScoped<LogModulesDataService>();
        builder.Services.AddScoped<ActingClientResolver>();
        builder.Services.AddSingleton(TimeProvider.System);

        builder.AddIdentityApi();
        builder.AddAuthorizationApi();
        builder.AddGroupsApi();
        builder.AddPluginsApi();
        builder.AddOrchestrationApi();

        // no data without --seed <folder> (TASK-ENG-060); the order of the seed comes from the references in the folder
        var seed = SeedEnvironment.FolderOf(builder.Configuration) is { } seedFolder
            ? new SeedEnvironment(seedFolder, builder.Configuration, modulesRoots)
            : null;
        if (seed is not null)
        {
            builder.Services.AddSingleton(seed);
            builder.Services.AddHostedService<StartupSeedService>();
        }

        foreach (var module in modulesRoots)
            module.Initialize(builder.Services, eventBus);

        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        seed?.Validate(app.Services);
        app.BindOrchestrationHostPorts(modulesRoots);

        // the panel lived under /panel/ before; old links and bookmarks go to its start page at the root
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/panel", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.Redirect("/");
                return;
            }

            await next(context);
        });

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.UseRateLimiter();
        // await app.StartAsync();
        // await Task.Delay(TimeSpan.FromSeconds(5));
        // foreach (var modulesRoot in modulesRoots)
        // {
        //    var cast = (ModuleCompositionRootBase)modulesRoot;
        //    cast.LogBenchmark();
        //
        // }
        // await app.StopAsync();

        // the panel files and its deep links need no session (the fallback policy requires one); the api keeps its policies
        // the panel is served at the root: its pages are only /, /login and /my/..., so an unknown api path stays a 401
        // or 404 of the api and never becomes the index of the panel
        app.MapStaticAssets().AllowAnonymous();
        app.MapFallbackToFile("/", "index.html").AllowAnonymous();
        app.MapFallbackToFile("login", "index.html").AllowAnonymous();
        app.MapFallbackToFile("my/{*path:nonfile}", "index.html").AllowAnonymous();
        // a missing file under /my (a dot in the last segment) is a plain 404, not the fallback policy's 401
        app.MapFallback("my/{*path}", () => Results.NotFound()).AllowAnonymous();

        app.MapIdentityApi();
        app.MapAuthorizationApi();
        app.MapGroupsApi();
        app.MapOrchestrationApi();
        app.MapPluginsApi();
        app.MapAccountAntiforgeryEndpoints();

        // only a client token connects; the server closes the connection when the token expires or the client is
        // revoked, the client refreshes the token over http and connects again
        app.MapHub<AppHub>(Connections.HubName, options => options.CloseOnAuthenticationExpiration = true)
            .RequireAuthorization(AuthPolicies.Client);

        mapExtra?.Invoke(app);
        return app;
    }
}
