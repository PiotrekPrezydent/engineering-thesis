using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Authorization.Application.Access.Schema;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Authorization.Infrastructure;

// loads the access schema from the database, or stops the host when the database has the schema of another version of
// the modules. In StartingAsync, because the workers of the module start in StartAsync and already need the schema
public class AccessSchemaStartup : IHostedLifecycleService
{
    private readonly string _expectedFingerprint;
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly AccessSchemaStore _store;
    private readonly ILogger<AccessSchemaStartup> _logger;

    public AccessSchemaStartup(string expectedFingerprint, IModuleCompositionRoot compositionRoot, AccessSchemaStore store, ILogger<AccessSchemaStartup> logger)
    {
        _expectedFingerprint = expectedFingerprint;
        _compositionRoot = compositionRoot;
        _store = store;
        _logger = logger;
    }

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        await using var scope = _compositionRoot.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAccessSchemaRepository>();

        var fingerprint = await repository.FindFingerprintAsync(cancellationToken);
        if (fingerprint != _expectedFingerprint)
            throw new InvalidOperationException(
                $"The access schema in the database ({fingerprint ?? "none"}) is not the schema of the modules ({_expectedFingerprint}), run Dara.MigrationService");

        _store.Load(await repository.GetAsync(cancellationToken));
        _logger.LogInformation("ACCESS SCHEMA LOADED {Fingerprint}", fingerprint);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
