namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

public sealed class ModuleQueuesHealthOptions
{
    // a pending message older than this means the queue does not keep up or keeps failing
    public TimeSpan MaxPendingAge { get; set; } = TimeSpan.FromMinutes(10);
}
