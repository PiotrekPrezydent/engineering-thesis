using Dara.Api.Common.Hosting;
using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Orchestration.Seeding;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Orchestration.Infrastructure;

namespace Dara.Api.Modules.Orchestration;

// what the host adds for the orchestration module: its http endpoints, its hub notifications in Notifications/
// (registered by the scan of the assembly) and the adapters of the hub for its ports (presence, steps to clients)
public static class OrchestrationApi
{
    public static void AddOrchestrationApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddSeedType<GroupAgentSettings, GroupAgentSettingsSeedHandler>();
        builder.Services.AddScoped<GroupOwnerResolver>();
        builder.Services.AddSingleton(PlanStepDispatchOptions.Read(builder.Configuration));
    }

    // the module built its container with the adapters before the host existed, they get the host services now
    public static void BindOrchestrationHostPorts(this WebApplication app, IEnumerable<IModuleCompositionRoot> modulesRoots)
    {
        foreach (var root in modulesRoots.OfType<OrchestrationCompositionRoot>())
        {
            (root.ParticipantPresence as IHostBound)?.Bind(app.Services);
            (root.PlanStepDispatcher as IHostBound)?.Bind(app.Services);
        }
    }

    public static void MapOrchestrationApi(this WebApplication app)
    {
        app.MapOrchestrationEndpoints();
    }
}
