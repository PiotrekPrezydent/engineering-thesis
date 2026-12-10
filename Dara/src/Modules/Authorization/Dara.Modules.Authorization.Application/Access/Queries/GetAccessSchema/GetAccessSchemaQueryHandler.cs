using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access.Schema;

namespace Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;

public class GetAccessSchemaQueryHandler : IQueryHandler<GetAccessSchemaQuery, List<AccessResourceDto>>
{
    private readonly AccessSchemaStore _schema;

    public GetAccessSchemaQueryHandler(AccessSchemaStore schema)
    {
        _schema = schema;
    }

    public Task<List<AccessResourceDto>> HandleAsync(GetAccessSchemaQuery query)
    {
        return Task.FromResult(_schema.Schema.Resources
            .Select(r => new AccessResourceDto(
                r.Resource.Name,
                r.Relations.Select(x => new AccessRelationDto(x.Relation.Name, SubjectTypes.AllowedBy(x).ToList())).ToList(),
                r.Permissions.Select(p => new AccessPermissionDto(p.Permission.Name, Describe(p.Expression))).ToList()))
            .ToList());
    }

    // the notation of SpiceDB: + is or, & is and, - is except, -> goes through a relation to its subject
    private static string Describe(PermissionExpression expression) => expression switch
    {
        RelationTerm t => t.Relation.Name,
        PermissionTerm t => t.Permission.Name,
        ThroughRelationTerm t => $"{t.Via.Name}->{t.Relation.Name}",
        ThroughPermissionTerm t => $"{t.Via.Name}->{t.Permission.Name}",
        SelfTerm => "self",
        Union u => string.Join(" + ", u.Operands.Select(DescribeOperand)),
        Intersection i => string.Join(" & ", i.Operands.Select(DescribeOperand)),
        Exclusion e => $"{DescribeOperand(e.Base)} - {DescribeOperand(e.Excluded)}",
        _ => throw new InvalidOperationException($"Unknown permission expression {expression.GetType().Name}")
    };

    private static string DescribeOperand(PermissionExpression operand) =>
        operand is Union or Intersection or Exclusion ? $"({Describe(operand)})" : Describe(operand);
}
