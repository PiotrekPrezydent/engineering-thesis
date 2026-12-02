using System.Reflection;
using System.Threading.Channels;
using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.BuildingBlocks.Infrastructure.Common.Types;
using Dara.Server.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Server.BuildingBlocks.Integration;

namespace Dara.Server.Apps.API.Common.Notifications;

// every IHubNotificationHandler of the assembly subscribes its event on the bus (once per event type, an event may have
// several handlers); the events go through one channel to HubNotificationsProcessor, which calls the handlers of the
// event in one scope; a repeat of an event (same type and EventId, a retried outbox message) does not enter the
// channel (HubNotificationsDeduplicator)
public static class HubNotificationsSetup
{
    public static void AddHubNotifications(this IServiceCollection services, Assembly assembly, IEventBus eventBus)
    {
        var channel = Channel.CreateUnbounded<IIntegrationEvent>();
        var deduplicator = new HubNotificationsDeduplicator();
        services.AddSingleton(channel);
        services.AddSingleton(deduplicator);
        services.AddSingleton(eventBus);

        var handlers = assembly.GetImplementationsOfOpenGeneric(typeof(IHubNotificationHandler<>)).ToList();

        foreach (var handler in handlers)
            services.AddScoped(handler.Interface, handler.Implementation);

        foreach (var eventType in handlers.Select(h => h.Interface.GenericTypeArguments[0]).Distinct())
        {
            var eventTypeKey = Activator.CreateInstance(typeof(TypeKey<>).MakeGenericType(eventType)) as ITypeKey<IIntegrationEvent>;
            eventTypeKey!.ExecuteGenericAction(new ChannelWriterIntegrationEventRegistrator(channel, deduplicator, eventBus));
        }

        services.AddHostedService<HubNotificationsProcessor>();
    }

    private class ChannelWriterIntegrationEventRegistrator(Channel<IIntegrationEvent> channel,
        HubNotificationsDeduplicator deduplicator, IEventBus eventBus) : ITypeKeyAction<IIntegrationEvent>
    {
        public void Execute<TType>(ITypeKey<IIntegrationEvent> typeKey) where TType : IIntegrationEvent
        {
            var handler = new ChannelWriterIntegrationEventHandler<TType>(channel, deduplicator);
            eventBus.Subscribe(handler);
        }
    }
}
