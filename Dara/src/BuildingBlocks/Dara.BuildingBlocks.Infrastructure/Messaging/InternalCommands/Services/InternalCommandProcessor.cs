using System.Reflection;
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
    private static readonly MethodInfo ExecuteMethod =
        typeof(InternalCommandProcessor).GetMethod(nameof(ExecuteAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly DbContext _context;
    private readonly IInternalCommandRepository _repository;
    private readonly IInternalCommandsTypeMapper _typeMapper;
    private readonly MessageSerializer _serializer;
    private readonly ICommandExecutor _commandExecutor;
    private readonly CommandCancellation _cancellation;
    private readonly ModuleMessagingOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InternalCommandProcessor> _logger;

    public InternalCommandProcessor(DbContext context, IInternalCommandRepository repository, IInternalCommandsTypeMapper typeMapper,
        MessageSerializer serializer, ICommandExecutor commandExecutor, CommandCancellation cancellation, ModuleMessagingOptions options,
        TimeProvider timeProvider, ILogger<InternalCommandProcessor> logger)
    {
        _context = context;
        _repository = repository;
        _typeMapper = typeMapper;
        _serializer = serializer;
        _commandExecutor = commandExecutor;
        _cancellation = cancellation;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessAsync(Guid commandId, CancellationToken ct)
    {
        var command = await _repository.GetAsync(commandId, ct);
        if (command == null || command.ProcessedDate != null || command.ParkedAt != null)
            return;

        using var trace = MessageTrace.Continue(command.Type, command.TraceParent);
        _logger.LogDebug("Processing internal command {CommandId} {CommandType}, attempt {Attempt}", commandId, command.Type, command.Attempts + 1);

        var payload = _serializer.Read<ICommand>(command.Type, command.Data, _typeMapper.GetTypeForCommandWithTypeName);

        // tracked only; the unit of work of the command handler saves it together with the changes of the handler
        command.MarkProcessed(_timeProvider.GetUtcNow().UtcDateTime);

        _cancellation.Set(ct);
        await (Task)ExecuteMethod.MakeGenericMethod(payload.GetType()).Invoke(this, [payload])!;

        // a handler without the unit of work decorator; nothing to save after a committed handler
        await _context.SaveChangesAsync(CancellationToken.None);

        _logger.LogDebug("Processed internal command {CommandId} {CommandType}", commandId, command.Type);
    }

    public async Task RecordFailureAsync(Guid commandId, Exception error, CancellationToken ct)
    {
        var command = await _repository.GetAsync(commandId, ct);
        if (command == null || command.ProcessedDate != null || command.ParkedAt != null)
            return;

        using var trace = MessageTrace.Continue(command.Type, command.TraceParent);
        command.RecordFailure(error, _timeProvider.GetUtcNow().UtcDateTime, _options.Retry);
        await _context.SaveChangesAsync(ct);

        // the later commands with the ordering key of a parked one go on
        if (command.ParkedAt != null)
            _logger.LogError(error, "Internal command {CommandId} {CommandType} failed {Attempts} time(s), it is parked", commandId, command.Type, command.Attempts);
        else
            _logger.LogWarning("Internal command {CommandId} {CommandType} failed {Attempts} time(s), next attempt at {NextAttemptAt:O}", commandId, command.Type, command.Attempts, command.NextAttemptAt);
    }

    // called with the runtime type of the command, so the container finds its handler; dynamic does not see an internal type
    private async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await _commandExecutor.ExecuteAsync(command);
    }
}
