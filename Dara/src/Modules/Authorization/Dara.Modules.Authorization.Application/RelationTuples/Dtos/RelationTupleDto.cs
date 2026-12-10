using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Dtos;

public record RelationTupleDto(string ObjectType, Guid ObjectId, string Relation, string SubjectType, Guid SubjectId)
{
    public static RelationTupleDto From(RelationTuple tuple) =>
        new(tuple.ObjectType, Guid.Parse(tuple.ObjectId), tuple.Relation, tuple.SubjectType, Guid.Parse(tuple.SubjectId));
}
