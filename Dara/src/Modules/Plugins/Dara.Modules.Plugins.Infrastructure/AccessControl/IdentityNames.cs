using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

// accounts belong to another module, only the names are shared; the merged schema is checked, so a wrong name fails there
internal static class IdentityNames
{
    public static readonly Resource User = new("user");

    public static readonly Permission GetUser = new("get_user");
    public static readonly Permission ManageUser = new("manage_user");
}
