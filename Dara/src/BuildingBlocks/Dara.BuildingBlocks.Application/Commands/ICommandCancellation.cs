namespace Dara.BuildingBlocks.Application.Commands;

// for a handler that waits for something outside the server. The token is cancelled when the server stops while a queued command runs;
// such a command ends with OperationCanceledException, saves nothing and runs again after the start. It is never cancelled for a
// command that did not come from the queue
public interface ICommandCancellation
{
    CancellationToken Token { get; }
}
