using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.Mediation.Decorators;
using Dara.BuildingBlocks.UnitTests.Messages;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.UnitTests;

public class CommandLogTests
{
    // the values of a command may be a password or a prompt
    private const string Secret = "secret value";

    [Fact]
    public async Task DoneCommandLeavesItsNameWithoutItsValues()
    {
        var log = await HandleAsync(() => { });

        Assert.Equal(LogLevel.Information, log.Level);
        Assert.StartsWith("EffectCommand done in ", log.Message);
        Assert.DoesNotContain(Secret, log.Message);
    }

    [Fact]
    public async Task RefusedCommandLeavesTheReasonOfTheRefusal()
    {
        var log = await HandleAsync(() => throw new BusinessRuleValidationException(new BrokenRule()));

        Assert.Equal(LogLevel.Information, log.Level);
        Assert.StartsWith("EffectCommand refused in ", log.Message);
        Assert.EndsWith(new BrokenRule().Message, log.Message);
    }

    // the text of an unexpected error may contain the values
    [Fact]
    public async Task FailedCommandLeavesOnlyTheTypeOfTheError()
    {
        var log = await HandleAsync(() => throw new InvalidOperationException(Secret));

        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.StartsWith("EffectCommand failed in ", log.Message);
        Assert.EndsWith(nameof(InvalidOperationException), log.Message);
        Assert.DoesNotContain(Secret, log.Message);
        // a log writes an exception it gets with its text
        Assert.Null(log.Error);
    }

    private static async Task<(LogLevel Level, string Message, Exception? Error)> HandleAsync(Action handle)
    {
        var logger = new RecordingLogger();
        var decorator = new CommandHandlerLoggingDecorator<EffectCommand>(logger, new Handler(handle));

        // the error goes on to the caller
        var error = await Record.ExceptionAsync(() => decorator.HandleAsync(new EffectCommand(Secret)));

        Assert.Equal(logger.Entries.Single().Message.Contains(" done "), error is null);
        return logger.Entries.Single();
    }

    private class Handler(Action handle) : ICommandHandler<EffectCommand>
    {
        public Task HandleAsync(EffectCommand command)
        {
            handle();
            return Task.CompletedTask;
        }
    }

    private class RecordingLogger : ILogger<CommandHandlerLoggingDecorator<EffectCommand>>
    {
        public List<(LogLevel Level, string Message, Exception? Error)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }

    private class BrokenRule : IBusinessRule
    {
        public string Message => "the lamp is taken";
        public bool IsBroken() => true;
    }
}
