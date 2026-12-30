namespace Dara.BuildingBlocks.Domain.Events;

// init, so an event read back from the outbox keeps its id and its time
public abstract record DomainEventBase : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();

    // the domain has no clock, so the unit of work gives the time when it saves the event
    public DateTime OccurredOn { get; init; }
}
