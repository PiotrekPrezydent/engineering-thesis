using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Handlers;

public class NoEffectCommandHandler : ICommandHandler<NoEffectCommand>
{
    public Task HandleAsync(NoEffectCommand command) => Task.CompletedTask;
}
