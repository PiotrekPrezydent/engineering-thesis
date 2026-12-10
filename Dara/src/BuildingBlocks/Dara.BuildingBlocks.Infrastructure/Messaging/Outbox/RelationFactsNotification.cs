using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;

// relation facts of one commit in the order of their domain events
public sealed record RelationFactsNotification(Guid NotificationId, IReadOnlyList<RelationFact> Facts) : IDomainEventNotification;
