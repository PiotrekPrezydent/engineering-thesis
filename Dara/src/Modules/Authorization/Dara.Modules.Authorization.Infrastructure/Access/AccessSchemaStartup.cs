using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Authorization.Infrastructure.Access;

// a hosted service of the host, before any other starts (the inbox loops, the endpoints): joins the access schemas of
// all modules of the host into one and checks it; an invalid schema stops the host
public class AccessSchemaStartup : IHostedLifecycleService
{
    private readonly AuthorizationCompositionRoot _root;
    private readonly IServiceProvider _rootServices;

    public AccessSchemaStartup(AuthorizationCompositionRoot root, IServiceProvider rootServices)
    {
        _root = root;
        _rootServices = rootServices;
    }

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        var schema = AccessSchemaDefinitions.ToSchema(_rootServices.GetServices<ModuleAccessSchema>());
        await using var scope = _root.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<AccessSchemaProvider>().Load(schema);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}