namespace Dara.BuildingBlocks.Integration.AccessControl;

// one change of the relation tuples as plain names and ids, e.g. Add group:{id}#member@member:{id}
public sealed record RelationChange(
    RelationChangeKind Kind,
    string ObjectType,
    Guid ObjectId,
    string? Relation = null,
    string? SubjectType = null,
    Guid? SubjectId = null);
