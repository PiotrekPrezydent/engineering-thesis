using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.RelationTuples.GetMyRelations;

public class GetMyRelationsQueryHandler : IQueryHandler<GetMyRelationsQuery, List<RelationTupleDto>>
{
    private readonly IReadModel _readModel;
    private readonly IAccessSchemaProvider _schema;

    public GetMyRelationsQueryHandler(IReadModel readModel, IAccessSchemaProvider schema)
    {
        _readModel = readModel;
        _schema = schema;
    }

    public async Task<List<RelationTupleDto>> HandleAsync(GetMyRelationsQuery query)
    {
        var subjectId = EntityIds.Of(query.SenderId);
        var callerType = _schema.Current.CallerType;
        var tuples = await _readModel.Query<RelationTuple>().Where(t => t.SubjectType == callerType && t.SubjectId == subjectId).ToListAsync();
        return tuples
            .OrderBy(t => t.ObjectType, StringComparer.Ordinal).ThenBy(t => t.Relation, StringComparer.Ordinal).ThenBy(t => t.ObjectId, StringComparer.Ordinal)
            .Select(t => new RelationTupleDto(t.ObjectType, t.ObjectId, t.Relation, t.SubjectType, t.SubjectId))
            .ToList();
    }
}