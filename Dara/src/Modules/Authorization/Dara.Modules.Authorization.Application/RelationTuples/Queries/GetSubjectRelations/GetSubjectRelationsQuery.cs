using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;

// the relations in which the client or its account is the subject; for the information of a client, a decision is
// always CheckPermissionQuery
public record GetSubjectRelationsQuery(Guid ClientId, Guid UserId) : IQuery<List<RelationTupleDto>>;
