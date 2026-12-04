using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// one marker of a resource policy: after the domain event of the type, publish what Publish makes of it (a relation
// established or removed, an entity removed)
public sealed record RelationEventMarker(Type DomainEventType, Func<IDomainEvent, IEventBus, Task> Publish);

// the domain events of a module after which it publishes its relations to Authorization (ADR-0035, point 20): the
// outbox processor calls PublishAsync after the handlers of the notification of the event, so the relation leaves the
// module with the change of its state (the notification is written to the outbox in the same transaction)
public sealed class RelationEventMap
{
    public static readonly RelationEventMap Empty = new([]);

    private readonly Dictionary<Type, List<Func<IDomainEvent, IEventBus, Task>>> _markers;

    public RelationEventMap(IEnumerable<RelationEventMarker> markers)
    {
        _markers = markers.GroupBy(m => m.DomainEventType).ToDictionary(g => g.Key, g => g.Select(m => m.Publish).ToList());
    }

    public IReadOnlyCollection<Type> DomainEventTypes => _markers.Keys;

    public async Task PublishAsync(IDomainEvent domainEvent, IEventBus eventBus)
    {
        if (!_markers.TryGetValue(domainEvent.GetType(), out var publishers))
            return;

        foreach (var publish in publishers)
            await publish(domainEvent, eventBus);
    }
}
