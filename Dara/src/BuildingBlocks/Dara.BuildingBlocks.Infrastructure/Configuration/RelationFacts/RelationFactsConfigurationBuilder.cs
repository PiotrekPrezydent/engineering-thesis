using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;

// a module says here which of its domain events add or remove which relations
public sealed class RelationFactsConfigurationBuilder
{
    readonly Dictionary<Type, Func<IDomainEvent, IEnumerable<RelationFact>>> _map = [];

    public RelationFactsConfigurationBuilder On<TEvent>(Func<TEvent, IEnumerable<RelationFact>> facts) where TEvent : IDomainEvent
    {
        if (!_map.TryAdd(typeof(TEvent), domainEvent => facts((TEvent)domainEvent)))
            throw new InvalidOperationException($"{typeof(TEvent).Name} is mapped to relation facts twice");

        return this;
    }

    public ModuleRelationFactsConfiguration Build() => new(_map);
}
