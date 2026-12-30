using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;

internal class GetSubjectRelationsQueryHandler : IQueryHandler<GetSubjectRelationsQuery, List<RelationTupleDto>>
{
    // names from identity; this module knows the other modules only by the names in the graph
    private const string ClientType = "client";
    private const string UserType = "user";

    private readonly IReadModel _readModel;

    public GetSubjectRelationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<RelationTupleDto>> HandleAsync(GetSubjectRelationsQuery query)
    {
        var clientId = query.ClientId.ToString();
        var userId = query.UserId.ToString();
        var tuples = await _readModel.Query<RelationTuple>()
            .Where(t => t.IsActive && t.SubjectRelation == null
                && ((t.SubjectType == ClientType && t.SubjectId == clientId) || (t.SubjectType == UserType && t.SubjectId == userId)))
            .OrderBy(t => t.ObjectType).ThenBy(t => t.Relation).ThenBy(t => t.ObjectId)
            .ToListAsync();

        return tuples.Select(RelationTupleDto.From).ToList();
    }
}
