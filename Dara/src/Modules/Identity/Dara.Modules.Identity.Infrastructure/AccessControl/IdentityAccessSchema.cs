using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

public sealed class IdentityAccessSchema : IModuleAccessSchema
{
    public AccessSchema Schema => AccessSchema.Of(UserAccess.Definition, ClientAccess.Definition);
}
