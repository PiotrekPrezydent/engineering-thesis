using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// lets an expression start with a plain name: Author | Parent.To(ConfigureGroupAgent)
public static class PermissionExpressionOperators
{
    extension(Relation relation)
    {
        // goes through the relation to the parent and asks there
        public PermissionExpression To(Relation parentRelation) => new ThroughRelationTerm(relation, parentRelation);
        public PermissionExpression To(Permission parentPermission) => new ThroughPermissionTerm(relation, parentPermission);

        public static PermissionExpression operator |(Relation left, PermissionExpression right) => (PermissionExpression)left | right;
        public static PermissionExpression operator &(Relation left, PermissionExpression right) => (PermissionExpression)left & right;
        public static PermissionExpression operator -(Relation left, PermissionExpression right) => (PermissionExpression)left - right;
    }

    extension(Permission)
    {
        public static PermissionExpression operator |(Permission left, PermissionExpression right) => (PermissionExpression)left | right;
        public static PermissionExpression operator &(Permission left, PermissionExpression right) => (PermissionExpression)left & right;
        public static PermissionExpression operator -(Permission left, PermissionExpression right) => (PermissionExpression)left - right;
    }
}
