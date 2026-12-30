using Dara.BuildingBlocks.Domain.Events;

namespace Dara.BuildingBlocks.UnitTests.DataAccess;

// raises the events a test gives it
public class TestAggregate : Entity
{
    public Guid Id { get; private set; } = Guid.NewGuid();

    public void Raise(IDomainEvent domainEvent) => AddDomainEvent(domainEvent);
}
