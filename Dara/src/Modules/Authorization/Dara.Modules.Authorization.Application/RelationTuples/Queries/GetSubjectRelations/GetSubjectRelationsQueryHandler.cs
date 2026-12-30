using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;

internal class GetSubjectRelationsQueryHandler : IQueryHandler<GetSubjectRelationsQuery, List<RelationTupleDto>>
{
    private readonly IReadModel _readModel;

    public GetSubjectRelationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<RelationTupleDto>> HandleAsync(GetSubjectRelationsQuery query)
    {
        var types = query.Subjects.Select(s => s.Type).ToList();
        var ids = query.Subjects.Select(s => s.Id.ToString()).ToList();

        // an id belongs to one type only, so the pairs need no comparison
        var tuples = await _readModel.Query<RelationTuple>()
            .Where(t => t.IsActive && t.SubjectRelation == null && types.Contains(t.SubjectType) && ids.Contains(t.SubjectId))
            .OrderBy(t => t.ObjectType).ThenBy(t => t.Relation).ThenBy(t => t.ObjectId)
            .ToListAsync();

        return tuples.Select(RelationTupleDto.From).ToList();
    }
}
