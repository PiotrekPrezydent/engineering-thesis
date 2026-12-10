using System.Text.Json.Serialization;

namespace Dara.BuildingBlocks.Integration.Authorization;

[JsonConverter(typeof(JsonStringEnumConverter<RelationFactKind>))]
public enum RelationFactKind
{
    Add,
    Remove,
    // every relation of the object, it has no relation and no subject
    RemoveObject
}
