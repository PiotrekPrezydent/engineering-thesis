using Dara.BuildingBlocks.Application.Commands;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;

// one per scope, set by the processor of the queued command
public class CommandCancellation : ICommandCancellation
{
    public CancellationToken Token { get; private set; }

    public void Set(CancellationToken token)
    {
        Token = token;
    }
}
