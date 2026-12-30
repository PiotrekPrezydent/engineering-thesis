using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Domain.Rules;

namespace Dara.BuildingBlocks.Domain.Entities;

public abstract class Entity
{
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
    readonly List<IDomainEvent> _domainEvents = new();
    
    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }

    protected void AddDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }

    // static, so a factory checks the rules of an entity that does not exist yet the same way
    protected static void CheckRule(IBusinessRule rule)
    {
        BusinessRules.Check(rule);
    }
}