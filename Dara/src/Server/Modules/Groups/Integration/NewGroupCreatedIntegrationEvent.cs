using Dara.Server.BuildingBlocks.Integration;

namespace Dara.Server.Modules.Groups.Integration;

public record NewGroupCreatedIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; }
    public Guid GroupOwnerId { get; }

    // the orchestration module puts it into the planning prompt
    public string GroupName { get; }
    
    public NewGroupCreatedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, Guid groupOwnerId, string groupName) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        GroupOwnerId = groupOwnerId;
        GroupName = groupName;
    }
}