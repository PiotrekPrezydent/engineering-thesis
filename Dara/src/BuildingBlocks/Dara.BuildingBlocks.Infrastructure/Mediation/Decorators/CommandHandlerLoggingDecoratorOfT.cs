using Dara.BuildingBlocks.Application.Commands;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Mediation.Decorators;

public class CommandHandlerLoggingDecorator<TCommand, TResult> : ICommandHandler<TCommand, TResult> where TCommand : ICommand<TResult>
{
    private readonly ILogger<CommandHandlerLoggingDecorator<TCommand, TResult>> _logger;
    private readonly ICommandHandler<TCommand, TResult> _decorated;

    public CommandHandlerLoggingDecorator(ILogger<CommandHandlerLoggingDecorator<TCommand, TResult>> logger, ICommandHandler<TCommand, TResult> decorated)
    {
        _logger = logger;
        _decorated = decorated;
    }

    public Task<TResult> HandleAsync(TCommand command)
    {
        return CommandLog.RunAsync<TCommand, TResult>(_logger, () => _decorated.HandleAsync(command));
    }
}
