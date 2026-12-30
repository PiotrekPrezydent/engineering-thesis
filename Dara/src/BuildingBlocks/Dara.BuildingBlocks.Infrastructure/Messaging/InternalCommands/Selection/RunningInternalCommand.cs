namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Selection;

public sealed record RunningInternalCommand(Guid Id, string? OrderingKey, string? ConcurrencyGroup);
