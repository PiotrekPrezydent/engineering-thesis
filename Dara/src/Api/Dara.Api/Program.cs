using Dara.Api.Common;
using Dara.Api.Extensions;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Application;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Infrastructure;

namespace Dara.Api;

// the host only composes: what each part adds is in Extensions/, the endpoints of the modules in Modules/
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

        // Dara/.env overrides appsettings.json; first, because the modules read the configuration in AddModule
        builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, ".env"));

        builder.AddPanel();
        builder.AddDaraAuthentication();
        builder.AddDaraAuthorization();
        builder.AddDaraHub();
        // minimal api checks the token only on endpoints that bind a form (the panel)
        builder.Services.AddAntiforgery();
        builder.Services.AddProblemDetails();

        // one bus per host, so several hosts in one process (tests) do not share events
        var eventBus = new InMemoryEventBus();
        builder.Services.AddSingleton<IEventBus>(eventBus);

        builder.Services
            .AddModule<IIdentityModule>(builder.Configuration, new IdentityCompositionRoot(), eventBus)
            .AddModule<IAuthorizationModule>(builder.Configuration, new AuthorizationCompositionRoot(), eventBus)
            .AddModule<IGroupsModule>(builder.Configuration, new GroupsCompositionRoot(), eventBus)
            .AddModule<IPluginsModule>(builder.Configuration, new PluginsCompositionRoot(), eventBus)
            .AddModule<IOrchestrationModule>(builder.Configuration, new OrchestrationCompositionRoot(), eventBus);

        builder.AddIdentityApi();

        return builder;
    }

    public static WebApplication ConfigureApplication(WebApplication app)
    {
        app.UsePanelRedirect();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.UseRateLimiter();

        app.MapPanel();
        app.MapIdentityApi();
        app.MapAuthorizationApi();
        app.MapGroupsApi();
        app.MapPluginsApi();
        app.MapOrchestrationApi();
        app.MapAccountAntiforgeryEndpoints();
        app.MapDaraHub();

        return app;
    }
}
