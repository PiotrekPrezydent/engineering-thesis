using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// who has a permission on an object, as a tree
public abstract record PermissionExpression
{
    // terms of one level are joined with or, Except takes away from the whole level
    public sealed class Builder
    {
        readonly List<PermissionExpression> _operands = [];
        readonly List<PermissionExpression> _excluded = [];

        public Builder Relation(Relation relation) => Add(new RelationTerm(relation));
        public Builder Permission(Permission permission) => Add(new PermissionTerm(permission));
        public Builder Through(Relation via, Relation relation) => Add(new ThroughRelationTerm(via, relation));
        public Builder Through(Relation via, Permission permission) => Add(new ThroughPermissionTerm(via, permission));
        public Builder Self() => Add(new SelfTerm());

        public Builder AnyOf(Action<Builder> configure) => Add(Nested(configure).Build());
        public Builder AllOf(Action<Builder> configure) => Add(Nested(configure).Build(operands => new Intersection(operands)));

        public Builder Except(Action<Builder> configure)
        {
            _excluded.Add(Nested(configure).Build());
            return this;
        }

        public PermissionExpression Build() => Build(operands => new Union(operands));

        PermissionExpression Build(Func<IReadOnlyList<PermissionExpression>, PermissionExpression> combine)
        {
            if (_operands.Count == 0)
                throw new InvalidOperationException("Permission expression has no terms");

            var expression = _operands.Count == 1 ? _operands[0] : combine([.. _operands]);
            if (_excluded.Count == 0)
                return expression;

            return new Exclusion(expression, _excluded.Count == 1 ? _excluded[0] : new Union([.. _excluded]));
        }

        Builder Add(PermissionExpression expression)
        {
            _operands.Add(expression);
            return this;
        }

        static Builder Nested(Action<Builder> configure)
        {
            var builder = new Builder();
            configure(builder);
            return builder;
        }
    }
}

// who is in the relation with the object
public sealed record RelationTerm(Relation Relation) : PermissionExpression;

// who has another permission on the same object
public sealed record PermissionTerm(Permission Permission) : PermissionExpression;

// who is in the relation with a parent the via relation points to
public sealed record ThroughRelationTerm(Relation Via, Relation Relation) : PermissionExpression;

// who has the permission on a parent the via relation points to
public sealed record ThroughPermissionTerm(Relation Via, Permission Permission) : PermissionExpression;

// the object itself
public sealed record SelfTerm : PermissionExpression;

public sealed record Union(IReadOnlyList<PermissionExpression> Operands) : PermissionExpression;

public sealed record Intersection(IReadOnlyList<PermissionExpression> Operands) : PermissionExpression;

public sealed record Exclusion(PermissionExpression Base, PermissionExpression Excluded) : PermissionExpression;
