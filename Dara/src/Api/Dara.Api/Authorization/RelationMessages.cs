using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Groups.Application;
using Dara.Modules.Identity.Application;
using Dara.Modules.Plugins.Application;
using Microsoft.EntityFrameworkCore;

namespace Dara.Api.Authorization;

// are there messages that may still change the relation graph. An object is saved together with the outbox message that
// carries its relations, and the message goes from there to the inbox of Authorization. The outboxes are read first: a
// message is in the inbox before it leaves the outbox, so a moving one is not missed. Parked messages do not count, they
// move only when someone starts them again. A new module that declares relations belongs to the list
public sealed class RelationMessages
{
    private static readonly Type[] Sources = [typeof(IIdentityModule), typeof(IPluginsModule), typeof(IGroupsModule)];

    private readonly IServiceProvider _services;

    public RelationMessages(IServiceProvider services)
    {
        _services = services;
    }

    public async Task<bool> AreWaitingAsync(CancellationToken cancellationToken)
    {
        foreach (var source in Sources)
        {
            if (await IsAnyWaitingAsync<OutboxMessage>(source, cancellationToken))
                return true;
        }

        return await IsAnyWaitingAsync<InboxMessage>(typeof(IAuthorizationModule), cancellationToken);
    }

    private async Task<bool> IsAnyWaitingAsync<TMessage>(Type module, CancellationToken cancellationToken) where TMessage : RetryableMessage
    {
        await using var scope = _services.GetRequiredKeyedService<IModuleCompositionRoot>(module).CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DbContext>().Set<TMessage>()
            .AnyAsync(m => m.ProcessedDate == null && m.ParkedAt == null, cancellationToken);
    }
}
