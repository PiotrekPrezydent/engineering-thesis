using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveRelation;

// a module published that the relation holds no more (RelationRemovedIntegrationEvent)
public record RemoveRelationCommand(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)
    : IOrderedInternalCommand
{
    [JsonIgnore]
    public string OrderingKey => RelationTuplesOrdering.Key;
}
