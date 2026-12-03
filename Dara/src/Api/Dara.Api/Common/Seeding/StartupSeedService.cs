using Dara.Api.Common.Diagnostics;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.GetUser;

namespace Dara.Api.Common.Seeding;

// only with --seed: runs the checked plan after the host started, so the outbox, inbox and command loops of modules
// already work; the seed needs an empty database (TASK-ENG-060-D04), every seeded value hangs on an account
public class StartupSeedService : IHostedLifecycleService
{
    private readonly ILogger<StartupSeedService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly SeedEnvironment _environment;
    private readonly IConfiguration _configuration;

    public StartupSeedService(ILogger<StartupSeedService> logger, IServiceProvider serviceProvider, SeedEnvironment environment, IConfiguration configuration)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _environment = environment;
        _configuration = configuration;
    }

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StartedAsync(CancellationToken cancellationToken)
    {
        var plan = _environment.Plan ?? throw new InvalidOperationException("the seed folder was not checked before the start");

        await using var scope = _serviceProvider.CreateAsyncScope();
        var users = await scope.ServiceProvider.GetRequiredService<IIdentityModule>()
            .ExecuteQueryAsync<GetAllUsersQuery, List<(Guid userId, string login)>>(new GetAllUsersQuery());
        if (users.Count > 0)
            throw new SeedException($"the seed needs an empty database, it has {users.Count} account(s): remove the database or start without --seed");

        _logger.LogInformation("Seed from {Folder}: {Keys} keys in {Levels} levels", plan.Folder, plan.Levels.Sum(l => l.Count), plan.Levels.Count);
        await new SeedRunner(_configuration, _logger).RunAsync(plan, scope.ServiceProvider, _environment.WaitForModulesAsync, cancellationToken);

        await scope.ServiceProvider.GetRequiredService<LogModulesDataService>().LogDataAsync();
    }

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
