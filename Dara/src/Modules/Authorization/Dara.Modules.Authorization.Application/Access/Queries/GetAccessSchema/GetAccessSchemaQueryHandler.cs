using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.Access.Queries.Dtos;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;

internal class GetAccessSchemaQueryHandler : IQueryHandler<GetAccessSchemaQuery, List<AccessResourceDto>>
{
    private readonly RelationGraph _graph;

    public GetAccessSchemaQueryHandler(RelationGraph graph)
    {
        _graph = graph;
    }

    // sorted by name, the graph itself has no order
    public Task<List<AccessResourceDto>> HandleAsync(GetAccessSchemaQuery query)
    {
        return Task.FromResult(_graph.Resources
            .OrderBy(r => r.Type)
            .Select(r => new AccessResourceDto(
                r.Type,
                r.Relations.OrderBy(x => x.Key).Select(x => new AccessRelationDto(x.Key, x.Value.Order().ToList())).ToList(),
                r.Permissions.OrderBy(p => p.Key).Select(p => new AccessPermissionDto(p.Key, Describe(p.Value))).ToList()))
            .ToList());
    }

    // the notation of SpiceDB: + is or, & is and, - is except, -> goes through a relation to its subject
    private static string Describe(CompiledRule rule) => rule switch
    {
        CompiledRule.Self => "self",
        CompiledRule.DirectRelation r => r.Relation,
        CompiledRule.ComputedUserset r => r.Permission,
        CompiledRule.TupleToUserset r => $"{r.TupleRelation}->{r.TargetName}",
        CompiledRule.Union r => string.Join(" + ", r.Children.Select(DescribeChild)),
        CompiledRule.Intersection r => string.Join(" & ", r.Children.Select(DescribeChild)),
        CompiledRule.Exclusion r => $"{DescribeChild(r.Base)} - {DescribeChild(r.Subtract)}",
        _ => throw new InvalidOperationException($"Unknown rule {rule.GetType().Name}")
    };

    private static string DescribeChild(CompiledRule child) =>
        child is CompiledRule.Union or CompiledRule.Intersection or CompiledRule.Exclusion ? $"({Describe(child)})" : Describe(child);
}
