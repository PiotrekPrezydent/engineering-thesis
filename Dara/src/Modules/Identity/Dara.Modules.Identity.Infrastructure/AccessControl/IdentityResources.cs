using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

public static class IdentityResources
{
    public static readonly Resource User = new("user");
    public static readonly Resource Client = new("client");
}
