using System.Text.Json;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Processing;
using Dara.BuildingBlocks.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;

public class InboxWriterIntegrationEventHandler<TIntegrationEvent> : IIntegrationEventHandler<TIntegrationEvent> where TIntegrationEvent : IIntegrationEvent
{
    readonly IModuleCompositionRoot  _compositionRoot;
    
    public InboxWriterIntegrationEventHandler(IModuleCompositionRoot compositionRoot)
    {
        _compositionRoot = compositionRoot;
    }
    
    public async Task HandleAsync(TIntegrationEvent integrationEvent)
    {
        using var scope = _compositionRoot.CreateScope();
        
        var repository = scope.ServiceProvider.GetRequiredService<IInboxRepository>();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        var mapper = scope.ServiceProvider.GetRequiredService<IInboxMessagesTypeMapper>();
        var signal = scope.ServiceProvider.GetRequiredService<InboxQueueSignal>();

        // a retried outbox message publishes the same event again; the inbox already has it, so this is a success
        if (await repository.ExistsAsync(integrationEvent.EventId, CancellationToken.None))
            return;

        var data = JsonSerializer.Serialize(integrationEvent,integrationEvent.GetType());
        var type = mapper.GetTypeNameForMessageWithType(integrationEvent.GetType());
        
        var message = new InboxMessage(
            integrationEvent.EventId,
            integrationEvent.OccurredOn,
            type,
            data
            );
        
        await repository.AddAsync(message, CancellationToken.None);
        await context.SaveChangesAsync(CancellationToken.None);
        
        signal.NotifyNewMessage();
    }
}