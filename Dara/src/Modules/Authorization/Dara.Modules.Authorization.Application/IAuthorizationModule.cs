using Dara.BuildingBlocks.Application;

namespace Dara.Modules.Authorization.Application;

// the host checks a permission with IsAuthorizedQuery (who calls, which permission, on which entity), like any other
// query of a module; no module calls it, the modules only publish the relations of their entities (ADR-0035)
public interface IAuthorizationModule : IModule
{
}
