namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;

public sealed record PendingInternalCommand(Guid Id, DateTime NextAttemptAt, string? OrderingKey, string? ConcurrencyGroup);
