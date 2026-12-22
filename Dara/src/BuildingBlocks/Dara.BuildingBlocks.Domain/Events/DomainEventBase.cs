namespace Dara.BuildingBlocks.Domain.Events;

// init, so an event read back from the outbox keeps the id and the time it was raised with
public abstract record DomainEventBase : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
}