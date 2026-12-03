using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Groups.Seeding;

namespace Dara.Api.Modules.Groups;

// what the host adds for the groups module; its http endpoints are in GroupsEndpoints.cs, its hub notifications
// in Notifications/ (registered by the scan of the assembly)
public static class GroupsApi
{
    public static void AddGroupsApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddSeedType<Group, GroupSeedHandler>();
    }

    public static void MapGroupsApi(this WebApplication app)
    {
        app.MapGroupsEndpoints();
    }
}
