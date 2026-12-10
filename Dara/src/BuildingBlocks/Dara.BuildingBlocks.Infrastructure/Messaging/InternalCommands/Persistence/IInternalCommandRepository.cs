namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;

public interface IInternalCommandRepository
{
    // commands neither processed nor parked, the oldest first; also those waiting for a retry, because they hold back
    // later commands with the same ordering key
    Task<IReadOnlyList<PendingInternalCommand>> GetPendingCommandsAsync(int maxCount, CancellationToken ct);

    Task<InternalCommand?> GetAsync(Guid id, CancellationToken ct);
}
