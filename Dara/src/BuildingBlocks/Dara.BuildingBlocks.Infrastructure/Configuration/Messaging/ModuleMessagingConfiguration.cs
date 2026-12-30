using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Analyzers.Attributes;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;

// the outbox, the inbox and the internal commands of a module and how their workers process and retry messages;
// the api keeps the defaults, test hosts set short delays
[GenerateBuilder]
public partial class ModuleMessagingConfiguration : IVisitable<ModuleMessagingConfiguration>
{
    public Type DomainNotificationOpenGenericType { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IEventMessageRepository<OutboxMessage>))]
    public ITypeKey<IEventMessageRepository<OutboxMessage>> OutboxRepository { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IEventMessageProcessor<OutboxMessage>))]
    public ITypeKey<IEventMessageProcessor<OutboxMessage>> OutboxProcessor { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IInboxRepository))]
    public ITypeKey<IInboxRepository> InboxRepository { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IEventMessageProcessor<InboxMessage>))]
    public ITypeKey<IEventMessageProcessor<InboxMessage>> InboxProcessor { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IInternalCommandScheduler))]
    public ITypeKey<IInternalCommandScheduler> InternalCommandScheduler { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IInternalCommandProcessor))]
    public ITypeKey<IInternalCommandProcessor> InternalCommandProcessor { get; set; }

    // messages of the outbox and the inbox taken in one pass
    public int BatchSize { get; set; } = 20;

    // the longest sleep of a worker without a signal
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(30);

    public RetryPolicy Retry { get; set; } = new(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5));

    public RetentionPolicy Retention { get; set; } = new(TimeSpan.FromDays(7), TimeSpan.FromDays(30), TimeSpan.FromHours(1));

    // internal commands of the module executed at once
    public int InternalCommandsParallelism { get; set; } = 4;

    // pending internal commands the worker looks at in one pass, the oldest first
    public int InternalCommandsLookahead { get; set; } = 200;

    // limits of concurrency groups (IConcurrencyLimitedInternalCommand); a group without an entry has no own limit
    public IReadOnlyDictionary<string, int> ConcurrencyLimits { get; set; } = new Dictionary<string, int>();

    // the clock of retries and of the queue order; tests may give a fake one
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    public void Accept(IVisitor<ModuleMessagingConfiguration> visitor)
    {
        visitor.Visit(this);
    }
}
