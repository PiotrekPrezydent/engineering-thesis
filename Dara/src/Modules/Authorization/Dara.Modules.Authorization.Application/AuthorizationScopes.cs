using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Authorization.Application;

// the server as a whole, only with ScopeIds.All
public static class AuthorizationScopes
{
    public static readonly ScopeDefinition Server = new("Authorization.Server");
}
