namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public interface IResourceSchemaBuilder
{
    IResourceSchemaBuilder AddRelation(RelationName relation, params SubjectTypeRef[] allowedSubjects);

    IResourceSchemaBuilder AddPermission(PermissionName permission, Func<IPermissionExpressionBuilder, IPermissionRule> build);
}
