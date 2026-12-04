namespace Dara.BuildingBlocks.Application.Authorization;

// the authorization declaration of one module: what its resource policies (ConfigureAccessControl of its composition
// root) build; ModuleCompositionRootBase checks it at start-up and adds it to the services of the host;
// Dara.MigrationService compiles the definitions of all modules into the one authorization schema in the database
// (ADR-0035); no module references Authorization or another module
public interface IModuleAuthorizationDefinition
{
    string ModuleName { get; }

    IEnumerable<EntityTypeDefinition> GetEntityTypes();

    IEnumerable<PermissionDefinition> GetPermissions();

    IEnumerable<RoleDefinition> GetRoles();

    IEnumerable<RelationDefinition> GetRelations() => [];
}

public sealed record ModuleAuthorizationDefinition(
    string ModuleName,
    IReadOnlyList<EntityTypeDefinition> EntityTypes,
    IReadOnlyList<PermissionDefinition> Permissions,
    IReadOnlyList<RoleDefinition> Roles,
    IReadOnlyList<RelationDefinition> Relations) : IModuleAuthorizationDefinition
{
    public IEnumerable<EntityTypeDefinition> GetEntityTypes() => EntityTypes;

    public IEnumerable<PermissionDefinition> GetPermissions() => Permissions;

    public IEnumerable<RoleDefinition> GetRoles() => Roles;

    public IEnumerable<RelationDefinition> GetRelations() => Relations;
}
