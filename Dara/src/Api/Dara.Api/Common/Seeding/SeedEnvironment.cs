using Dara.BuildingBlocks.Infrastructure.Configuration;

namespace Dara.Api.Common.Seeding;

// the seed of this start: the folder of --seed (configuration key "seed", relative to the current folder), its plan
// checked after the build of the host, and the wait for the queues of the modules between levels
public class SeedEnvironment
{
    public const string FolderKey = "seed";

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    private readonly IReadOnlyList<IModuleCompositionRoot> _modulesRoots;

    public string Folder { get; }

    // how long the seed waits after a level until the modules took its events (Seed:WaitTimeout)
    public TimeSpan WaitTimeout { get; }

    // set by Validate, before the host starts
    public SeedPlan? Plan { get; private set; }

    public SeedEnvironment(string folder, IConfiguration configuration, IReadOnlyList<IModuleCompositionRoot> modulesRoots)
    {
        Folder = Path.GetFullPath(folder);
        WaitTimeout = configuration.GetValue("Seed:WaitTimeout", TimeSpan.FromSeconds(10));
        _modulesRoots = modulesRoots;
    }

    // the folder of --seed, null without the flag
    public static string? FolderOf(IConfiguration configuration)
    {
        var folder = configuration[FolderKey];
        return string.IsNullOrWhiteSpace(folder) ? null : folder;
    }

    // throws SeedValidationException with every error of the folder
    public void Validate(IServiceProvider services)
    {
        Plan = SeedPlan.Load(Folder, services.GetServices<SeedTypeRegistration>(), services.GetRequiredService<IConfiguration>());
    }

    // the queues of every module are empty in two reads in a row (TASK-ENG-060-D03): an event of the last level may
    // still be on its way from the outbox of one module to the inbox of another between two reads
    public async Task WaitForModulesAsync(CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(WaitTimeout);

        var emptyReads = 0;
        var waitingOn = "";
        while (true)
        {
            var allEmpty = true;
            foreach (var root in _modulesRoots)
            {
                var state = await root.ReadQueuesAsync(cancellationToken);
                if (state.Failed is { } failed)
                    throw new SeedException($"the module {ModuleName(root)} failed a message of the seed ({failed}), see its log");
                if (!state.IsEmpty)
                {
                    allEmpty = false;
                    waitingOn = $"{ModuleName(root)} ({state.Pending} pending)";
                }
            }

            emptyReads = allEmpty ? emptyReads + 1 : 0;
            if (emptyReads >= 2)
                return;

            try
            {
                await Task.Delay(PollInterval, timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new SeedException($"the seed waited {WaitTimeout.TotalSeconds} s (Seed:WaitTimeout) for the queues of {waitingOn}");
            }
        }
    }

    private static string ModuleName(IModuleCompositionRoot root)
    {
        return root.GetType().Name.Replace("CompositionRoot", "");
    }
}
