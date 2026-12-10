using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record ResourceSchema(
    Resource Resource,
    IReadOnlyList<RelationSchema> Relations,
    IReadOnlyList<PermissionSchema> Permissions)
{
    public bool IsSubjectOnly => Relations.Count == 0 && Permissions.Count == 0;

    public sealed class Builder(Resource resource)
    {
        readonly List<RelationSchema> _relations = [];
        readonly List<PermissionSchema> _permissions = [];

        public Builder HasRelation(Relation relation, Action<RelationSchema.Builder> configure)
        {
            var builder = new RelationSchema.Builder(relation);
            configure(builder);
            _relations.Add(builder.Build());
            return this;
        }

        public Builder HasPermission(Permission permission, Action<PermissionExpression.Builder> configure)
        {
            var builder = new PermissionExpression.Builder();
            configure(builder);
            _permissions.Add(new PermissionSchema(permission, builder.Build()));
            return this;
        }

        public ResourceSchema Build() => new(resource, [.. _relations], [.. _permissions]);
    }
}
