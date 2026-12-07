using Dara.BuildingBlocks.Application;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;

namespace Dara.Api.Extensions;

// how AddModule joins a module to the host:
//
// - the root is a keyed singleton made by a factory: the host disposes what a factory returns, so at shutdown it
//   disposes the root and with it the container of the module (its workers and singletons). the key is the module
//   type, so each module resolves its own root. the host creates the root at its first resolve (the first request to
//   the module); a module that no request reached is not disposed.
// - one module scope per host scope (a keyed IServiceScope): the host scope disposes it at the end of a request, so
//   host calls do not share a module DbContext.
// - the workers of the module are instances: the host starts and stops them, the container of the module owns and
//   disposes them. AddHostedService has no overload for an instance and with a factory throws in TryAddEnumerable.
// - Initialize runs while the host services are being registered, so the configuration must be complete before
//   AddModule (Program adds .env first) and a module cannot use a service of the host.
public static class ModuleExtensions
{
    public static IServiceCollection AddModule<TModule>(this IServiceCollection services, IConfiguration configuration, IModuleCompositionRoot root, IEventBus eventBus)
        where TModule : class, IModule
    {
        root.Initialize(configuration, eventBus);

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
        services.AddKeyedScoped<IServiceScope>(key, (sp, k) => sp.GetRequiredKeyedService<IModuleCompositionRoot>(k).CreateScope());
        services.AddScoped<TModule>(sp => sp.GetRequiredKeyedService<IServiceScope>(key).ServiceProvider.GetRequiredService<TModule>());

        return services;
    }
}
