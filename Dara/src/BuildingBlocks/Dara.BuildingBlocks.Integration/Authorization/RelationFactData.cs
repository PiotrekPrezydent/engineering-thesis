namespace Dara.BuildingBlocks.Integration.Authorization;

// one relation fact as plain names and ids, e.g. Add group:{id}#member@member:{id}
public sealed record RelationFactData(
    RelationFactKind Kind,
    string Resource,
    Guid ResourceId,
    string? Relation = null,
    string? SubjectResource = null,
    Guid? SubjectId = null);
