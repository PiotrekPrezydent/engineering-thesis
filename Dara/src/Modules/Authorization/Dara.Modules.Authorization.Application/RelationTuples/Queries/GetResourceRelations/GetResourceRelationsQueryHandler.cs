using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetResourceRelations;

public class GetResourceRelationsQueryHandler : IQueryHandler<GetResourceRelationsQuery, List<RelationTupleDto>>
{
    private readonly IReadModel _readModel;
    private readonly IRelationTupleReader _tupleReader;
    private readonly RelationGraph _graph;

    public GetResourceRelationsQueryHandler(IReadModel readModel, IRelationTupleReader tupleReader, RelationGraph graph)
    {
        _readModel = readModel;
        _tupleReader = tupleReader;
        _graph = graph;
    }

    public async Task<List<RelationTupleDto>> HandleAsync(GetResourceRelationsQuery query)
    {
        var resourceType = query.ResourceType.Value;
        var rule = new GranterMustManageAccessRule(
            await new AccessEvaluator(_graph, _tupleReader).ManagesAccessAsync(query.CallerId, resourceType, query.ResourceId));
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);

        var resourceId = query.ResourceId.ToString();
        var tuples = await _readModel.Query<RelationTuple>()
            .Where(t => t.ObjectType == resourceType && t.ObjectId == resourceId && t.IsActive)
            .OrderBy(t => t.Relation).ThenBy(t => t.SubjectType).ThenBy(t => t.SubjectId)
            .ToListAsync();

        return tuples.Select(RelationTupleDto.From).ToList();
    }
}
