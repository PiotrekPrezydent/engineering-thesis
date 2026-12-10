using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// the owner is the first member, only its client is told
public record GroupCreatedIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public Guid OwnerId { get; init; }
    public string Name { get; init; }

    public GroupCreatedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, Guid ownerId, string name) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        OwnerId = ownerId;
        Name = name;
    }
}
