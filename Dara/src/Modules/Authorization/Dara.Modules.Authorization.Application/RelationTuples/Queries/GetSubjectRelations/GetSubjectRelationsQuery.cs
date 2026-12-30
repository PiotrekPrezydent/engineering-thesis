using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;

// the relations in which one of the subjects is named; for the information of a client, a decision is always
// CheckPermissionQuery
public record GetSubjectRelationsQuery(IReadOnlyList<RelationSubject> Subjects) : IQuery<List<RelationTupleDto>>;

// the type is a name of the graph, its module declares it
public record RelationSubject(string Type, Guid Id);
