namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record ResourceSchema(
    Resource Resource,
    IReadOnlyList<RelationSchema> Relations,
    IReadOnlyList<PermissionSchema> Permissions)
{
    public bool IsSubjectOnly => Relations.Count == 0 && Permissions.Count == 0;
}
