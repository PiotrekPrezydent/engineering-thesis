using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Common;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;

public class ModuleMessagingVisitor : IVisitor<ModuleMessagingConfiguration>
{
    private readonly ModuleReferencesConfiguration _referencesConfiguration;
    readonly IServiceCollection _services;

    public ModuleMessagingVisitor(ModuleReferencesConfiguration referencesConfiguration, IServiceCollection serviceCollection)
    {
        _referencesConfiguration = referencesConfiguration;
        _services = serviceCollection;
    }

    public void Visit(ModuleMessagingConfiguration instance)
    {
        // the workers read their batch, timeouts, retry and limits from it
        _services.AddSingleton(instance);
        _services.AddSingleton(instance.TimeProvider);

        _services.AddScoped(typeof(IEventMessageRepository<OutboxMessage>), instance.OutboxRepository.Value);
        _services.AddScoped<OutboxMessageContext>();
        _services.AddScoped<IOutboxMessageContext>(sp => sp.GetRequiredService<OutboxMessageContext>());
        _services.AddTransient(typeof(IEventMessageProcessor<OutboxMessage>), instance.OutboxProcessor.Value);

        _services.AddScoped(typeof(IInboxRepository), instance.InboxRepository.Value);
        _services.AddScoped<IEventMessageRepository<InboxMessage>>(sp => sp.GetRequiredService<IInboxRepository>());
        _services.AddTransient(typeof(IEventMessageProcessor<InboxMessage>), instance.InboxProcessor.Value);

        var notifications = _referencesConfiguration.ApplicationAssembly
            .GetImplementationsOfOpenGeneric(instance.DomainNotificationOpenGenericType).ToList();

        BiDictionary<Type, string> outboxMap = new();
        Dictionary<Type, Type> notificationsMap = new();

        foreach (var notification in notifications)
        {
            var domainEventType = notification.Interface.GenericTypeArguments[0];

            outboxMap.Add(notification.Implementation,notification.Implementation.Name);
            notificationsMap.Add(domainEventType, notification.Implementation);
        }

        _services.AddSingleton<IOutboxMessagesTypeMapper>(new OutboxMessagesTypeMapper(outboxMap));
        _services.AddSingleton<IDomainEventNotificationMapper>(new DomainEventNotificationMapper(notificationsMap));

        _services.AddScoped(typeof(IInternalCommandScheduler), instance.InternalCommandScheduler.Value);
        _services.AddScoped<CommandCancellation>();
        _services.AddScoped<ICommandCancellation>(sp => sp.GetRequiredService<CommandCancellation>());
        _services.AddScoped(typeof(IInternalCommandProcessor), instance.InternalCommandProcessor.Value);
        _services.AddScoped<IInternalCommandRepository, InternalCommandRepository>();
        _services.AddSingleton<IInternalCommandsTypeMapper>(InternalCommandsTypeMapper.FromAssembly(_referencesConfiguration.ApplicationAssembly));

        // one signal per type of message
        _services.AddSingleton(typeof(QueueSignal<>));

        _services.AddSingleton<EventMessageWorker<OutboxMessage>>();
        _services.AddSingleton<EventMessageWorker<InboxMessage>>();
        _services.AddSingleton<InternalCommandsBackgroundWorker>();
        _services.AddSingleton<ProcessedMessagesCleaner>();

        // the host reads the workers of the module as its hosted services (AddModule of the api)
        _services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<EventMessageWorker<OutboxMessage>>());
        _services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<EventMessageWorker<InboxMessage>>());
        _services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<InternalCommandsBackgroundWorker>());
        _services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<ProcessedMessagesCleaner>());
    }
}
