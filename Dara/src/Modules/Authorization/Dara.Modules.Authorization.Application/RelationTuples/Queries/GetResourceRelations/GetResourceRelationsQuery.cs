using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetResourceRelations;

// who has which relation to the object, for a caller who grants at least one of them
public record GetResourceRelationsQuery(Guid CallerId, ResourceType ResourceType, Guid ResourceId) : IQuery<List<RelationTupleDto>>;
