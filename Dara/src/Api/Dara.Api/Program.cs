using Dara.Api.Configuration;
using Dara.Api.Extensions;
using Dara.Api.Hubs.Connections;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Infrastructure;

namespace Dara.Api;

// the host only composes: what each part adds is in Extensions/, the endpoints of the modules in Modules/; it seeds
// nothing (Dara.MigrationService does)
public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = CreateApplicationBuilder(args);
        var app = ConfigureApplication(builder.Build());
        await app.RunAsync();
    }

    public static WebApplicationBuilder CreateApplicationBuilder(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            // tests run from their own assembly; the static web assets manifests carry the name of this host
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });

        // Dara/src/.env overrides appsettings.json; first, because the modules read the configuration in AddModule
        builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, ".env"));
        RequireSetting(builder.Configuration, "ConnectionStrings:Dara");

        builder.AddDaraForwardedHeaders();
        builder.AddPanel();
        builder.AddDaraAuthentication();
        builder.AddDaraAuthorization();
        builder.AddDaraProblems();
        builder.AddDaraRequestBodies();
        // minimal api checks the token only on endpoints that bind a form; the routes with a file check it themselves
        builder.Services.AddAntiforgery();

        // one bus per host, so several hosts in one process (tests) do not share events
        var eventBus = new InMemoryEventBus();
        builder.Services.AddSingleton<IEventBus>(eventBus);
        // the connections of the hub, also the port IClientConnections of Groups
        var connections = new ClientConnections();
        builder.AddDaraHub(eventBus, connections);

        // one relation graph builder for every module; Authorization last, it builds the graph from what the others
        // defined, and a wrong graph stops the host here
        var graphBuilder = AuthorizationCompositionRoot.GetBuilder();
        builder.Services
            .AddModule<IIdentityModule>(builder.Configuration, new IdentityCompositionRoot(), eventBus, graphBuilder)
            .AddModule<IGroupsModule>(builder.Configuration, new GroupsCompositionRoot(connections), eventBus, graphBuilder)
            .AddModule<IPluginsModule>(builder.Configuration, new PluginsCompositionRoot(), eventBus, graphBuilder)
            .AddModule<IAuthorizationModule>(builder.Configuration, new AuthorizationCompositionRoot(), eventBus, graphBuilder);

        builder.AddIdentityApi();
        builder.AddGroupsApi();
        builder.AddPluginsApi();

        return builder;
    }

    public static WebApplication ConfigureApplication(WebApplication app)
    {
        // first: the address and the scheme of the caller count in everything below
        app.UseForwardedHeaders();
        app.UseSecurityHeaders();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UsePanelOrigin();
        app.UseActingClient();
        app.UseAntiforgery();
        app.UseAccountLogin();
        app.UseRateLimiter();

        app.MapPanel();
        app.MapIdentityApi();
        app.MapAuthorizationApi();
        app.MapGroupsApi();
        app.MapPluginsApi();
        app.MapDaraHub();
        // the state of the queues of the modules: Healthy, Degraded or Unhealthy only, the numbers stay in the logs
        app.MapHealthChecks("/health").AllowAnonymous();

        return app;
    }

    // a secret of Dara/src/.env the host cannot start without; the message names the variable, never a value
    private static void RequireSetting(IConfiguration configuration, string key)
    {
        if (string.IsNullOrWhiteSpace(configuration[key]))
            throw new InvalidOperationException(
                $"{key.Replace(":", "__")} is missing: run Dara/scripts/setup-dev.ps1, it fills it in Dara/src/.env (see Dara/src/.env.example)");
    }
}
