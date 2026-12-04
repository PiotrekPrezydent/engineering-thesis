using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.EstablishRelation;

// a module published that the relation holds (RelationEstablishedIntegrationEvent)
public record EstablishRelationCommand(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)
    : IOrderedInternalCommand
{
    [JsonIgnore]
    public string OrderingKey => RelationTuplesOrdering.Key;
}
