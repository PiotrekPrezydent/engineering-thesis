using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;

// with SubjectRelation the subject is everybody in that relation with it
public record RelationTupleDto(string ObjectType, Guid ObjectId, string Relation, string SubjectType, Guid SubjectId, string? SubjectRelation)
{
    internal static RelationTupleDto From(RelationTuple tuple) =>
        new(tuple.ObjectType, Guid.Parse(tuple.ObjectId), tuple.Relation, tuple.SubjectType, Guid.Parse(tuple.SubjectId), tuple.SubjectRelation);
}
