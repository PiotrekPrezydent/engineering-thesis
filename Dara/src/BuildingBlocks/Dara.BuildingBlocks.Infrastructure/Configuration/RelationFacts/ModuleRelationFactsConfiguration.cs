using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;

public sealed class ModuleRelationFactsConfiguration : IVisitable<ModuleRelationFactsConfiguration>
{
    // relation facts by the type of the domain event
    public IReadOnlyDictionary<Type, Func<IDomainEvent, IEnumerable<RelationFact>>> Map { get; }

    public ModuleRelationFactsConfiguration(IReadOnlyDictionary<Type, Func<IDomainEvent, IEnumerable<RelationFact>>> map)
    {
        Map = map;
    }

    public void Accept(IVisitor<ModuleRelationFactsConfiguration> visitor)
    {
        visitor.Visit(this);
    }
}
