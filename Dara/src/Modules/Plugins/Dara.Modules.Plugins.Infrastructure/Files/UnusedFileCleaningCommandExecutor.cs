using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeleteUnusedReleaseFile;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// a release file goes to its server before the release is saved, and the save runs after the handler (two uploads at once, a
// name already taken), so only here is it known that the command failed; the files it sent are then queued for removal. Only
// a process stopped between the upload and the save leaves a file behind
internal class UnusedFileCleaningCommandExecutor : ICommandExecutor
{
    private readonly CommandExecutor _commands;
    private readonly ReleaseFileStorage _files;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UnusedFileCleaningCommandExecutor> _logger;

    public UnusedFileCleaningCommandExecutor(IHandlersResolver handlersResolver, ReleaseFileStorage files, IServiceScopeFactory scopeFactory,
        ILogger<UnusedFileCleaningCommandExecutor> logger)
    {
        _commands = new CommandExecutor(handlersResolver);
        _files = files;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        try
        {
            await _commands.ExecuteAsync(command);
        }
        catch
        {
            await QueueCleaningAsync();
            throw;
        }
    }

    public async Task<TCommandResult> ExecuteAsync<TCommand, TCommandResult>(TCommand command) where TCommand : ICommand<TCommandResult>
    {
        try
        {
            return await _commands.ExecuteAsync<TCommand, TCommandResult>(command);
        }
        catch
        {
            await QueueCleaningAsync();
            throw;
        }
    }

    // a scope of its own, the one of the command still tracks the changes that were not saved; the caller always gets the
    // error of the command, never one from here
    private async Task QueueCleaningAsync()
    {
        if (_files.SentFiles.Count == 0)
        {
            return;
        }

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var scheduler = scope.ServiceProvider.GetRequiredService<IInternalCommandScheduler>();
            foreach (var file in _files.SentFiles)
            {
                await scheduler.EnqueueAsync(new DeleteUnusedReleaseFileCommand(file.ServerId, file.FileKey));
            }

            await scope.ServiceProvider.GetRequiredService<PluginsContext>().SaveChangesAsync();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "FILES OF A FAILED COMMAND WERE NOT QUEUED FOR REMOVAL: {FileKeys}", _files.SentFiles.Select(f => f.FileKey));
        }
    }
}
