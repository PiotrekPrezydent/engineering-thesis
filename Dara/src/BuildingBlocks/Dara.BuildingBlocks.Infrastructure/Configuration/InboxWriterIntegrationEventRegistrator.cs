using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Services;
using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

// every integration event a module listens to goes to its inbox first
internal class InboxWriterIntegrationEventRegistrator(IModuleCompositionRoot compositionRoot, IEventBus eventBus) : ITypeKeyAction<IIntegrationEvent>
{
    public void Execute<TType>(ITypeKey<IIntegrationEvent> typeKey) where TType : IIntegrationEvent
    {
        var handler = new InboxWriterIntegrationEventHandler<TType>(compositionRoot);
        eventBus.Subscribe(handler);
    }
}
