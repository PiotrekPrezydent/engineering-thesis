namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// the three queues of a module together (outbox, inbox, internal commands): Pending messages wait for their turn or
// a retry, Parked ones failed for good; OldestPendingAge is null when none is pending; Failed is the type of a message
// with a failed attempt, null when none failed
public sealed record ModuleQueuesState(int Pending, int Parked, TimeSpan? OldestPendingAge, string? Failed)
{
    public bool IsEmpty => Pending == 0;
}
