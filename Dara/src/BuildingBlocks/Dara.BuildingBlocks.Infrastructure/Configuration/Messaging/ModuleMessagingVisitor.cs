using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Common;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Processing;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Processing;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;

public class ModuleMessagingVisitor : IVisitor<ModuleMessagingConfiguration>
{
    private readonly ModuleReferencesConfiguration _referencesConfiguration;
    readonly IServiceCollection _services;
    readonly IReadOnlyCollection<Type> _relationEventTypes;

    // relationEventTypes: the domain events the resource policies of the module mark (they reach the outbox, so the
    // relations leave with the change of the state); one without a notification of its own gets the generic one
    public ModuleMessagingVisitor(ModuleReferencesConfiguration referencesConfiguration, IServiceCollection serviceCollection,
        IReadOnlyCollection<Type>? relationEventTypes = null)
    {
        _referencesConfiguration = referencesConfiguration;
        _services = serviceCollection;
        _relationEventTypes = relationEventTypes ?? [];
    }
    
    public void Visit(ModuleMessagingConfiguration instance)
    {
        _services.AddScoped(typeof(IOutboxRepository),instance.OutboxRepository.Value);
        _services.AddTransient(typeof(IOutboxMessageProcessor),instance.OutboxProcessor.Value);
        
        _services.AddScoped(typeof(IInboxRepository),instance.InboxRepository.Value);
        _services.AddTransient(typeof(IInboxMessageProcessor),instance.InboxProcessor.Value);
        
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

        foreach (var domainEventType in _relationEventTypes.Where(t => !notificationsMap.ContainsKey(t)))
        {
            var notificationType = typeof(DomainEventNotificationBase<>).MakeGenericType(domainEventType);
            outboxMap.Add(notificationType, $"{domainEventType.Name}Notification");
            notificationsMap.Add(domainEventType, notificationType);
        }
        
        _services.AddSingleton<IOutboxMessagesTypeMapper>(new OutboxMessagesTypeMapper(outboxMap));
        _services.AddSingleton<IDomainEventNotificationMapper>(new DomainEventNotificationMapper(notificationsMap));

        _services.AddSingleton<OutboxQueueSignal>();
        _services.AddSingleton<InboxQueueSignal>();
        _services.AddSingleton<OutboxBackgroundWorker>();
        _services.AddSingleton<InboxBackgroundWorker>();
    }
    
}