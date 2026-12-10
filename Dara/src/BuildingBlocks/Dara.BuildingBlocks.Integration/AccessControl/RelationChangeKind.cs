using System.Text.Json.Serialization;

namespace Dara.BuildingBlocks.Integration.AccessControl;

[JsonConverter(typeof(JsonStringEnumConverter<RelationChangeKind>))]
public enum RelationChangeKind
{
    Add,
    Remove,
    // every relation of the object, so without a relation and a subject
    RemoveObject
}
