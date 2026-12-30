using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;

// a command of the module queued by IInternalCommandScheduler and executed by InternalCommandsBackgroundWorker
public class InternalCommand : RetryableMessage
{
    public Guid Id { get; private set; }

    // class name of the command from IInternalCommandsTypeMapper
    public string Type { get; private set; }

    // the command serialized with System.Text.Json
    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Data { get; private set; }

    // order of the queue; unique and increasing in a process, so it is not always the time of the clock
    public DateTime EnqueuedAt { get; private set; }

    // commands with the same key run one after another (IOrderedInternalCommand), null = no order
    public string? OrderingKey { get; private set; }

    // commands of one group share its limit (IConcurrencyLimitedInternalCommand), null = no group
    public string? ConcurrencyGroup { get; private set; }

    // ready at once by the clock; the place in the queue may be ahead of it when the clock went back
    public InternalCommand(Guid id, DateTime now, DateTime enqueuedAt, string type, string data, string? orderingKey, string? concurrencyGroup,
        string? traceParent) : base(now, traceParent)
    {
        Id = id;
        EnqueuedAt = enqueuedAt;
        Type = type;
        Data = data;
        OrderingKey = orderingKey;
        ConcurrencyGroup = concurrencyGroup;
    }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    private InternalCommand() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
}
