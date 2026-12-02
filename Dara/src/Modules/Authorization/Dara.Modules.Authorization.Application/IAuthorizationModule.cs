using Dara.BuildingBlocks.Application;

namespace Dara.Modules.Authorization.Application;

// the host checks a permission with IsAuthorizedQuery (who calls, which permission, on which resource), like any
// other query of a module; no module calls it
public interface IAuthorizationModule : IModule
{
}
