namespace Dara.Contracts.Authorization;

// one tuple of the graph: object#relation@subject, e.g. groups.group:{id}#owner@identity.client:{id}
public record RelationTupleSnapshot(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId);