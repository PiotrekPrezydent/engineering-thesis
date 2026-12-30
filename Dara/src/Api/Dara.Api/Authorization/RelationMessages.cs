using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.Modules.Authorization.Application;

namespace Dara.Api.Authorization;

// are there messages that may still change the relation graph. An object is saved together with the outbox message that
// carries its relations, and the message goes from there to the inbox of Authorization. The outboxes are read first: a
// message is in the inbox before it leaves the outbox, so a moving one is not missed
public sealed class RelationMessages
{
    private readonly IReadOnlyList<IModuleCompositionRoot> _sources;
    private readonly IModuleCompositionRoot _authorization;

    // modules: every module of the host, any of them may declare relations
    public RelationMessages(IEnumerable<IModuleCompositionRoot> modules, [FromKeyedServices(typeof(IAuthorizationModule))] IModuleCompositionRoot authorization)
    {
        _sources = modules.Where(m => m != authorization).ToList();
        _authorization = authorization;
    }

    public async Task<bool> AreWaitingAsync(CancellationToken cancellationToken)
    {
        foreach (var source in _sources)
        {
            if (await source.HasWaitingOutboxAsync(cancellationToken))
                return true;
        }

        return await _authorization.HasWaitingInboxAsync(cancellationToken);
    }
}
