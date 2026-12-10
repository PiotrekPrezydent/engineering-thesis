using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// who has a permission on an object, as a tree
public abstract record PermissionExpression
{
    // the object itself
    public static PermissionExpression Self => new SelfTerm();

    public static implicit operator PermissionExpression(Relation relation) => new RelationTerm(relation);
    public static implicit operator PermissionExpression(Permission permission) => new PermissionTerm(permission);

    // or, and, except; without brackets - binds first, then &, then |
    public static PermissionExpression operator |(PermissionExpression left, PermissionExpression right) =>
        new Union([.. left is Union l ? l.Operands : [left], .. right is Union r ? r.Operands : [right]]);

    public static PermissionExpression operator &(PermissionExpression left, PermissionExpression right) =>
        new Intersection([.. left is Intersection l ? l.Operands : [left], .. right is Intersection r ? r.Operands : [right]]);

    public static PermissionExpression operator -(PermissionExpression left, PermissionExpression right) => new Exclusion(left, right);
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
