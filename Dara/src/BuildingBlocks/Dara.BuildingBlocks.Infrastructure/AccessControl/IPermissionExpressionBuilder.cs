namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// who has a permission on an object
public interface IPermissionExpressionBuilder
{
    // the caller is the object itself
    IPermissionRule Self();

    // who is in the relation with the object
    IPermissionRule Relation(RelationName relation);

    // who has another permission on the same object
    IPermissionRule Permission(PermissionName permission);

    // who is in the relation with a parent, or has the permission on it; the first relation points to the parent
    IPermissionRule Traverse(RelationName relation, RelationName relationOnParent);
    IPermissionRule Traverse(RelationName relation, PermissionName permissionOnParent);

    IPermissionRule AnyOf(params IPermissionRule[] rules);
    IPermissionRule AllOf(params IPermissionRule[] rules);
    IPermissionRule Except(IPermissionRule @base, IPermissionRule subtract);
}
