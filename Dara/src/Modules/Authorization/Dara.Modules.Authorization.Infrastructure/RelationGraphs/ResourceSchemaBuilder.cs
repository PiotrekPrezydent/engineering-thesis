using System.Collections.Frozen;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Infrastructure.RelationGraphs;

internal sealed class ResourceSchemaBuilder : IResourceSchemaBuilder
{
    private static readonly PermissionExpressionBuilder Expressions = new();

    private readonly ResourceType _type;
    private readonly Dictionary<string, FrozenSet<string>> _relations = [];
    private readonly Dictionary<string, CompiledRule> _permissions = [];

    public ResourceSchemaBuilder(ResourceType type)
    {
        _type = type;
    }

    public IResourceSchemaBuilder AddRelation(RelationName relation, params SubjectTypeRef[] allowedSubjects)
    {
        if (!_relations.TryAdd(relation.Value, allowedSubjects.Select(s => s.ToString()).ToFrozenSet()))
            throw new InvalidOperationException($"Relation {relation} is defined twice on {_type}");

        return this;
    }

    public IResourceSchemaBuilder AddPermission(PermissionName permission, Func<IPermissionExpressionBuilder, IPermissionRule> build)
    {
        if (!_permissions.TryAdd(permission.Value, PermissionExpressionBuilder.Unwrap(build(Expressions))))
            throw new InvalidOperationException($"Permission {permission} is defined twice on {_type}");

        return this;
    }

    public CompiledResource Build() => new(_type.Value, _relations.ToFrozenDictionary(), _permissions.ToFrozenDictionary());
}
