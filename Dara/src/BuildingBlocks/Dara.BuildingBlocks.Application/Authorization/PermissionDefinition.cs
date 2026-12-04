namespace Dara.BuildingBlocks.Application.Authorization;

// what a caller may do on one entity of the type; the code is the code of the type, a colon and the
// action, e.g. "plugins.plugin:edit"; permissions only allow, everything else is denied; flat: only roles gather them
public sealed record PermissionDefinition(string Code, EntityTypeDefinition EntityType)
{
    // the permission that manages the additional roles on its entity, known by its code alone
    public bool ManagesAccess => string.Equals(Code, EntityType.ManageAccessPermissionCode, StringComparison.Ordinal);
}
