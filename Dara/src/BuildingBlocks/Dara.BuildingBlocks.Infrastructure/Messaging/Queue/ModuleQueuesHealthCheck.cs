using Dara.BuildingBlocks.Infrastructure.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

public sealed class ModuleQueuesHealthOptions
{
    // a pending message older than this means the queue does not keep up or keeps failing
    public TimeSpan MaxPendingAge { get; set; } = TimeSpan.FromMinutes(10);
}

// degraded, not unhealthy: the module still answers, only its background work needs a look
public sealed class ModuleQueuesHealthCheck : IHealthCheck
{
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly ModuleQueuesHealthOptions _options;

    public ModuleQueuesHealthCheck(IModuleCompositionRoot compositionRoot, ModuleQueuesHealthOptions options)
    {
        _compositionRoot = compositionRoot;
        _options = options;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var queues = await _compositionRoot.ReadQueuesAsync(cancellationToken);
        var data = new Dictionary<string, object>
        {
            ["pending"] = queues.Pending,
            ["parked"] = queues.Parked
        };
        if (queues.OldestPendingAge is { } age)
            data["oldestPendingAge"] = age;
        if (queues.Failed is { } failed)
            data["failed"] = failed;

        if (queues.Parked > 0)
            return HealthCheckResult.Degraded($"{queues.Parked} parked message(s)", data: data);

        if (queues.OldestPendingAge > _options.MaxPendingAge)
            return HealthCheckResult.Degraded($"The oldest pending message waits for {queues.OldestPendingAge}", data: data);

        return HealthCheckResult.Healthy(data: data);
    }
}
