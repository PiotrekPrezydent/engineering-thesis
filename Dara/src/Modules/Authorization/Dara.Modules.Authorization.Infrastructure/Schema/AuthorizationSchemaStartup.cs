using Dara.BuildingBlocks.Application.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Authorization.Infrastructure.Schema;

// a hosted service of the host, before any other starts (the inbox loops, the endpoints): the stored schema must be
// the schema the modules of this host declare, else the host refuses to start; the api never writes it, there is no
// synchronization of roles at start (ADR-0035); a module running in memory (a test host) has no Dara.MigrationService,
// so it writes the schema itself with the same writer
public class AuthorizationSchemaStartup : IHostedLifecycleService
{
    private readonly AuthorizationCompositionRoot _root;
    private readonly IServiceProvider _rootServices;
    private readonly bool _writesSchema;

    public AuthorizationSchemaStartup(AuthorizationCompositionRoot root, IServiceProvider rootServices, bool writesSchema)
    {
        _root = root;
        _rootServices = rootServices;
        _writesSchema = writesSchema;
    }

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        var definitions = _rootServices.GetServices<IModuleAuthorizationDefinition>().ToList();
        await using var scope = _root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthorizationContext>();

        if (_writesSchema)
            await AuthorizationSchemaWriter.WriteAsync(context, definitions, DateTime.UtcNow, cancellationToken);

        var stored = await new AuthorizationSchemaRepository(context).FindAsync(cancellationToken);
        var hash = AuthorizationSchemaWriter.HashOf(definitions);
        if (stored is null)
            throw new InvalidOperationException("the database of Authorization has no authorization schema: run Dara.MigrationService first");
        if (stored.Hash != hash)
            throw new InvalidOperationException(
                $"the authorization schema in the database ({stored.Hash[..12]}) is not the schema of the modules ({hash[..12]}): run Dara.MigrationService first");

        scope.ServiceProvider.GetRequiredService<AuthorizationSchemaProvider>().Load(stored.Restore());
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
