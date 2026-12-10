using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Selection;

public sealed record InternalCommandSelection(IReadOnlyList<PendingInternalCommand> Ready, DateTime? NextAttemptAt);
