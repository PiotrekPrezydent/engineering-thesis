using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Infrastructure.RelationGraphs;

internal sealed class PermissionExpressionBuilder : IPermissionExpressionBuilder
{
    public IPermissionRule Self() =>
        new PermissionRule(new CompiledRule.Self());

    public IPermissionRule Relation(RelationName relation) =>
        new PermissionRule(new CompiledRule.DirectRelation(relation.Value));

    public IPermissionRule Permission(PermissionName permission) =>
        new PermissionRule(new CompiledRule.ComputedUserset(permission.Value));

    public IPermissionRule Traverse(RelationName relation, RelationName relationOnParent) =>
        new PermissionRule(new CompiledRule.TupleToUserset(relation.Value, relationOnParent.Value, IsPermission: false));

    public IPermissionRule Traverse(RelationName relation, PermissionName permissionOnParent) =>
        new PermissionRule(new CompiledRule.TupleToUserset(relation.Value, permissionOnParent.Value, IsPermission: true));

    public IPermissionRule AnyOf(params IPermissionRule[] rules) =>
        new PermissionRule(new CompiledRule.Union([.. rules.Select(Unwrap)]));

    public IPermissionRule AllOf(params IPermissionRule[] rules) =>
        new PermissionRule(new CompiledRule.Intersection([.. rules.Select(Unwrap)]));

    public IPermissionRule Except(IPermissionRule @base, IPermissionRule subtract) =>
        new PermissionRule(new CompiledRule.Exclusion(Unwrap(@base), Unwrap(subtract)));

    public static CompiledRule Unwrap(IPermissionRule rule) => ((PermissionRule)rule).Rule;
}
