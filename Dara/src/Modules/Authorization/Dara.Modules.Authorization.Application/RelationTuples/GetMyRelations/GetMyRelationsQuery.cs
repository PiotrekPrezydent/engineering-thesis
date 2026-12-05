using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.RelationTuples.GetMyRelations;

// the tuples that name the sender as their subject, for the information of a client (not for decisions, those are
// IsAuthorizedQuery): what it was made the member, the owner or the editor of
public record GetMyRelationsQuery(Guid SenderId) : IQuery<List<RelationTupleDto>>;

public record RelationTupleDto(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId);