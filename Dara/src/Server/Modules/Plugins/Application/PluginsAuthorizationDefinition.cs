using Dara.Server.BuildingBlocks.Application.Authorization;

namespace Dara.Server.Modules.Plugins.Application;

// every module declares one; plugins has no scopes, permissions or roles until authorization covers collections and
// installation functions, so its endpoints only need a session
internal sealed class PluginsAuthorizationDefinition : IModuleAuthorizationDefinition
{
    public string ModuleName => "Plugins";

    public IEnumerable<ScopeDefinition> GetScopes() => [];

    public IEnumerable<PermissionDefinition> GetPermissions() => [];

    public IEnumerable<RoleDefinition> GetDefaultRoles() => [];
}
