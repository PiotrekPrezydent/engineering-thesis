using Dara.BuildingBlocks.Application;
using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dara.Api.Extensions;

// how AddModule joins a module to the host:
//
// - Initialize gets the one relation graph builder of the host: the module defines its resources, relations and
//   permissions in it; Authorization comes last and builds the graph (a wrong graph throws here, the host does not start).
// - the root is a keyed singleton made by a factory: the host disposes what a factory returns, so at shutdown it
//   disposes the root and with it the container of the module (its workers and singletons). the key is the module
//   type, so each module resolves its own root. the host creates the root at its first resolve (the first request to
//   the module); a module that no request reached is not disposed. what asks every module takes the roots without a
//   key, there as instances, which the host does not dispose.
// - one module scope per host scope (a keyed IServiceScope): the host scope disposes it at the end of a request, so
//   host calls do not share a module DbContext.
// - the workers of the module are instances: the host starts and stops them, the container of the module owns and
//   disposes them. AddHostedService has no overload for an instance and with a factory throws in TryAddEnumerable.
// - the queues of the module are a health check named after the module (/health).
// - Initialize runs while the host services are being registered, so the configuration must be complete before
//   AddModule (Program adds .env first) and a module cannot use a service of the host.
public static class ModuleExtensions
{
    public static IServiceCollection AddModule<TModule>(this IServiceCollection services, IConfiguration configuration,
        IModuleCompositionRoot root, IEventBus eventBus, IRelationGraphBuilder graphBuilder)
        where TModule : class, IModule
    {
        root.Initialize(configuration, eventBus, graphBuilder);

        using (var scope = root.CreateScope())
        {
            // a module type the root does not declare fails here, not at the first request
            var isService = scope.ServiceProvider.GetRequiredService<IServiceProviderIsService>();
            if (!isService.IsService(typeof(TModule)))
                throw new InvalidOperationException($"{root.GetType().Name} does not register {typeof(TModule).Name}");

            // the outbox, inbox and internal commands workers of the module, started and stopped by the host
            foreach (var hostedService in scope.ServiceProvider.GetServices<IHostedService>())
                services.AddSingleton(hostedService);
        }

        var key = typeof(TModule);
        services.AddKeyedSingleton<IModuleCompositionRoot>(key, (_, _) => root);
        services.AddSingleton(root);
        services.AddKeyedScoped<IServiceScope>(key, (sp, k) => sp.GetRequiredKeyedService<IModuleCompositionRoot>(k).CreateScope());
        services.AddScoped<TModule>(sp => sp.GetRequiredKeyedService<IServiceScope>(key).ServiceProvider.GetRequiredService<TModule>());

        var healthOptions = new ModuleQueuesHealthOptions();
        services.AddHealthChecks().Add(new HealthCheckRegistration(
            root.ModuleName,
            _ => new ModuleQueuesHealthCheck(root, healthOptions),
            failureStatus: null,
            tags: null));

        return services;
    }
}
