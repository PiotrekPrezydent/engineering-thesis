using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveEntity;

// an entity is gone for good (EntityRemovedIntegrationEvent)
public record RemoveEntityCommand(string EntityType, string EntityId) : IOrderedInternalCommand
{
    [JsonIgnore]
    public string OrderingKey => RelationTuplesOrdering.Key;
}
