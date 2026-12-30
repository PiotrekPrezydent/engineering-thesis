using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.UnitTests.Messages;

public record TestIntegrationEvent(Guid EventId, DateTime OccurredOn, string Name) : IntegrationEventBase(EventId, OccurredOn);
