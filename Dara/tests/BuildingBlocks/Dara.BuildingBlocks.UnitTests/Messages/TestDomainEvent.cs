using Dara.BuildingBlocks.Domain.Events;

namespace Dara.BuildingBlocks.UnitTests.Messages;

public record TestDomainEvent(string Name) : DomainEventBase;
