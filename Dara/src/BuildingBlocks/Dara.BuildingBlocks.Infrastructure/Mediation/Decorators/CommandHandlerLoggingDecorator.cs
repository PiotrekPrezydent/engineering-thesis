using Dara.BuildingBlocks.Application.Commands;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Mediation.Decorators;

public class CommandHandlerLoggingDecorator<TCommand> : ICommandHandler<TCommand> where TCommand : ICommand
{
    private readonly ILogger<CommandHandlerLoggingDecorator<TCommand>> _logger;
    private readonly ICommandHandler<TCommand> _decorated;

    public CommandHandlerLoggingDecorator(ILogger<CommandHandlerLoggingDecorator<TCommand>> logger, ICommandHandler<TCommand> decorated)
    {
        _logger = logger;
        _decorated = decorated;
    }

    public async Task HandleAsync(TCommand command)
    {
        await CommandLog.RunAsync<TCommand, bool>(_logger, async () =>
        {
            await _decorated.HandleAsync(command);
            return true;
        });
    }
}
