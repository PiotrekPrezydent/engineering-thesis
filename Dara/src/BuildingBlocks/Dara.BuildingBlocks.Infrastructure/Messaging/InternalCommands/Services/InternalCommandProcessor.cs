using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;

public class InternalCommandProcessor : IInternalCommandProcessor
{
    private readonly DbContext _context;
    private readonly IInternalCommandRepository _repository;
    private readonly IInternalCommandsTypeMapper _typeMapper;
    private readonly ICommandExecutor _commandExecutor;
    private readonly ModuleMessagingConfiguration _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InternalCommandProcessor> _logger;

    public InternalCommandProcessor(DbContext context, IInternalCommandRepository repository, IInternalCommandsTypeMapper typeMapper, ICommandExecutor commandExecutor, ModuleMessagingConfiguration options, TimeProvider timeProvider, ILogger<InternalCommandProcessor> logger)
    {
        _context = context;
        _repository = repository;
        _typeMapper = typeMapper;
        _commandExecutor = commandExecutor;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessAsync(Guid commandId, CancellationToken ct)
    {
        var command = await _repository.GetAsync(commandId, ct);
        if (command == null || command.ProcessedDate != null || command.ParkedAt != null)
            return;

        _logger.LogDebug("STARTING INTERNAL COMMAND {CommandId} {CommandType}, attempt {Attempt}", commandId, command.Type, command.Attempts + 1);

        var payload = MessageContentReader.Read<ICommand>(command.Type, command.Data, _typeMapper.GetTypeForCommandWithTypeName);

        // tracked only; the unit of work of the command handler saves it together with the changes of the handler
        command.MarkProcessed(_timeProvider.GetUtcNow().UtcDateTime);

        await ExecuteAsync((dynamic)payload);

        // a handler without the unit of work decorator; nothing to save after a committed handler
        await _context.SaveChangesAsync(CancellationToken.None);

        _logger.LogDebug("PROCESSED INTERNAL COMMAND {CommandId} {CommandType}", commandId, command.Type);
    }

    public async Task RecordFailureAsync(Guid commandId, Exception error, CancellationToken ct)
    {
        var command = await _repository.GetAsync(commandId, ct);
        if (command == null || command.ProcessedDate != null || command.ParkedAt != null)
            return;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (RetryPolicy.IsPermanent(error))
        {
            // the later commands with its ordering key go on
            command.Park(error, now);
            await _context.SaveChangesAsync(ct);
            _logger.LogError(error, "INTERNAL COMMAND {CommandId} {CommandType} CANNOT BE PROCESSED, IT IS PARKED", commandId, command.Type);
            return;
        }

        command.RecordFailure(error, now, _options.Retry);
        await _context.SaveChangesAsync(ct);

        _logger.LogWarning("INTERNAL COMMAND {CommandId} {CommandType} FAILED {Attempts} TIME(S), NEXT ATTEMPT AT {NextAttemptAt:O}", commandId, command.Type, command.Attempts, command.NextAttemptAt);
    }

    // dynamic gives the runtime type of the command, so the container finds its handler
    private Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        return _commandExecutor.ExecuteAsync(command);
    }
}
