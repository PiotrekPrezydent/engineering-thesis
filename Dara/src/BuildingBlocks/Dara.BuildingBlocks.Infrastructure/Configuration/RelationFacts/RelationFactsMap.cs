using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;

public sealed class RelationFactsMap
{
    readonly IReadOnlyDictionary<Type, Func<IDomainEvent, IEnumerable<RelationFact>>> _map;

    public RelationFactsMap(IReadOnlyDictionary<Type, Func<IDomainEvent, IEnumerable<RelationFact>>> map)
    {
        _map = map;
    }

    // false for an event that changes no relation
    public bool TryGetFacts(IDomainEvent domainEvent, out IReadOnlyList<RelationFact> facts)
    {
        facts = _map.TryGetValue(domainEvent.GetType(), out var getFacts) ? getFacts(domainEvent).ToList() : [];
        return facts.Count > 0;
    }
}
