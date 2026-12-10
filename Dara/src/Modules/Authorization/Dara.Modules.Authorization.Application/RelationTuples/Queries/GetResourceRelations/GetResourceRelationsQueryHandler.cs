using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Application.RelationTuples.Dtos;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.RelationTuples.Queries.GetResourceRelations;

public class GetResourceRelationsQueryHandler : IQueryHandler<GetResourceRelationsQuery, List<RelationTupleDto>>
{
    private readonly IReadModel _readModel;
    private readonly IRelationGraph _graph;
    private readonly AccessSchemaStore _schema;

    public GetResourceRelationsQueryHandler(IReadModel readModel, IRelationGraph graph, AccessSchemaStore schema)
    {
        _readModel = readModel;
        _graph = graph;
        _schema = schema;
    }

    public async Task<List<RelationTupleDto>> HandleAsync(GetResourceRelationsQuery query)
    {
        var resource = new Resource(query.ResourceType).Ref(query.ResourceId);
        var rule = new GranterMustManageAccessRule(await new AccessEvaluator(_schema, _graph).ManagesAccessAsync(query.CallerId, resource));
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);

        var resourceId = query.ResourceId.ToString();
        var tuples = await _readModel.Query<RelationTuple>()
            .Where(t => t.ObjectType == query.ResourceType && t.ObjectId == resourceId)
            .OrderBy(t => t.Relation).ThenBy(t => t.SubjectType).ThenBy(t => t.SubjectId)
            .ToListAsync();

        return tuples.Select(RelationTupleDto.From).ToList();
    }
}
