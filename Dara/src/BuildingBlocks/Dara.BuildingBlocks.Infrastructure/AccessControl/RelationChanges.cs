using Dara.BuildingBlocks.Integration.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// makes the changes of RelationTuplesChangedIntegrationEvent from the names of a module, so a mixed up name does not compile
public static class RelationChanges
{
    public static RelationChange Add(ResourceType objectType, Guid objectId, RelationName relation, ResourceType subjectType, Guid subjectId) =>
        new(RelationChangeKind.Add, objectType.Value, objectId, relation.Value, subjectType.Value, subjectId);

    public static RelationChange Remove(ResourceType objectType, Guid objectId, RelationName relation, ResourceType subjectType, Guid subjectId) =>
        new(RelationChangeKind.Remove, objectType.Value, objectId, relation.Value, subjectType.Value, subjectId);

    // every relation in which it is the object or the subject
    public static RelationChange RemoveObject(ResourceType objectType, Guid objectId) =>
        new(RelationChangeKind.RemoveObject, objectType.Value, objectId);
}
