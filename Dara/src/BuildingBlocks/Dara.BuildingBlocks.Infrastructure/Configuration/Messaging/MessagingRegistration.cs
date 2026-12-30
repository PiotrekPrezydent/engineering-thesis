using System.Reflection;
using System.Text.Json;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Common;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention.Services;
using Dara.BuildingBlocks.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;

public static class MessagingRegistration
{
    // the outbox, the inbox and the internal commands of the module with their workers
    public static IServiceCollection AddModuleMessaging<TContext>(this IServiceCollection services, Assembly application,
        ModuleMessagingOptions options, JsonSerializerOptions json) where TContext : DbContext
    {
        services.AddSingleton(options);
        services.AddSingleton(new MessageSerializer(json));
        services.AddSingleton(TimeProvider.System);
        // one signal per type of message
        services.AddSingleton(typeof(QueueSignal<>));

        services.AddOutbox<TContext>(application);
        services.AddInbox<TContext>(application);
        services.AddInternalCommands(application);
        services.AddWorker<ProcessedMessagesCleaner>();

        return services;
    }

    // every integration event the module handles goes to its inbox first
    public static void SubscribeInbox(this IEventBus eventBus, Assembly application, IModuleCompositionRoot compositionRoot)
    {
        var subscribe = typeof(MessagingRegistration).GetMethod(nameof(SubscribeInboxTo), BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var eventType in HandledIntegrationEvents(application))
            subscribe.MakeGenericMethod(eventType).Invoke(null, [eventBus, compositionRoot]);
    }

    private static void SubscribeInboxTo<TEvent>(IEventBus eventBus, IModuleCompositionRoot compositionRoot) where TEvent : IIntegrationEvent
    {
        eventBus.Subscribe(new InboxWriterIntegrationEventHandler<TEvent>(compositionRoot));
    }

    private static void AddOutbox<TContext>(this IServiceCollection services, Assembly application) where TContext : DbContext
    {
        var messageNames = new BiDictionary<Type, string>();
        var notificationsOfEvents = new Dictionary<Type, Type>();
        foreach (var notification in application.GetImplementationsOfOpenGeneric(typeof(IDomainEventNotification<>)))
        {
            messageNames.Add(notification.Implementation, notification.Implementation.Name);
            notificationsOfEvents.Add(notification.Interface.GenericTypeArguments[0], notification.Implementation);
        }

        services.AddSingleton<IOutboxMessagesTypeMapper>(new OutboxMessagesTypeMapper(messageNames));
        services.AddSingleton<IDomainEventNotificationMapper>(new DomainEventNotificationMapper(notificationsOfEvents));
        services.AddScoped<IEventMessageRepository<OutboxMessage>, OutboxRepository<TContext>>();
        services.AddScoped<OutboxMessageContext>();
        services.AddScoped<IOutboxMessageContext>(sp => sp.GetRequiredService<OutboxMessageContext>());
        services.AddTransient<IEventMessageProcessor<OutboxMessage>, OutboxMessageProcessor>();
        services.AddWorker<EventMessageWorker<OutboxMessage>>();
    }

    private static void AddInbox<TContext>(this IServiceCollection services, Assembly application) where TContext : DbContext
    {
        var messageNames = new BiDictionary<Type, string>();
        foreach (var eventType in HandledIntegrationEvents(application))
            messageNames.Add(eventType, eventType.Name);

        services.AddSingleton<IInboxMessagesTypeMapper>(new InboxMessagesTypeMapper(messageNames));
        services.AddScoped<IInboxRepository, InboxRepository<TContext>>();
        services.AddScoped<IEventMessageRepository<InboxMessage>>(sp => sp.GetRequiredService<IInboxRepository>());
        services.AddTransient<IEventMessageProcessor<InboxMessage>, InboxMessageProcessor>();
        services.AddWorker<EventMessageWorker<InboxMessage>>();
    }

    private static void AddInternalCommands(this IServiceCollection services, Assembly application)
    {
        services.AddSingleton<IInternalCommandsTypeMapper>(InternalCommandsTypeMapper.FromAssembly(application));
        services.AddScoped<IInternalCommandRepository, InternalCommandRepository>();
        services.AddScoped<IInternalCommandScheduler, InternalCommandScheduler>();
        services.AddScoped<CommandCancellation>();
        services.AddScoped<ICommandCancellation>(sp => sp.GetRequiredService<CommandCancellation>());
        services.AddScoped<IInternalCommandProcessor, InternalCommandProcessor>();
        services.AddWorker<InternalCommandsBackgroundWorker>();
    }

    // the host reads the workers of the module as its hosted services (AddModule of the api)
    private static void AddWorker<TWorker>(this IServiceCollection services) where TWorker : class, IHostedService
    {
        services.AddSingleton<TWorker>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<TWorker>());
    }

    // one event may have several handlers in the module, the inbox keeps it once
    private static IEnumerable<Type> HandledIntegrationEvents(Assembly application)
    {
        return application.GetImplementationsOfOpenGeneric(typeof(IIntegrationEventHandler<>))
            .Select(handler => handler.Interface.GenericTypeArguments[0])
            .Distinct();
    }
}
