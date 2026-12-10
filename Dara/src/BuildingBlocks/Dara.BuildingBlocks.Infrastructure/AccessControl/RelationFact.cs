using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// a relation that appeared or disappeared, read as object, relation, subject: group:{id}#member@member:{id}
public sealed record RelationFact(RelationFactKind Kind, ResourceRef Object, Relation? Relation, ResourceRef? Subject)
{
    public static RelationFact Add(ResourceRef obj, Relation relation, ResourceRef subject) =>
        new(RelationFactKind.Add, obj, relation, subject);

    public static RelationFact Remove(ResourceRef obj, Relation relation, ResourceRef subject) =>
        new(RelationFactKind.Remove, obj, relation, subject);

    public static RelationFact RemoveObject(ResourceRef obj) =>
        new(RelationFactKind.RemoveObject, obj, null, null);

    public RelationFactData ToData() =>
        new(Kind, Object.Resource.Name, Object.Id, Relation?.Name, Subject?.Resource.Name, Subject?.Id);
}
