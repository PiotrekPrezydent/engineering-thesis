using static Dara.Modules.Authorization.IntegrationTests.AccessWorld;

namespace Dara.Modules.Authorization.IntegrationTests;

// the lists of the api (accounts, storage servers, plugins, runs) show what the caller may see and nothing else
public class ResourceListTests(AccessWorld world) : IClassFixture<AccessWorld>
{
    [Theory]
    [InlineData(AnnasPhone, "user", "get_user", Anna)]
    [InlineData(AnnasLostPhone, "user", "get_user")]
    // an own server, a server of another account that made this one a reader, none
    [InlineData(AnnasPanel, "storage_server", "get_storage_server", AnnasServer)]
    [InlineData(BensPhone, "storage_server", "get_storage_server", AnnasServer)]
    [InlineData(DansPhone, "storage_server", "get_storage_server")]
    // an own plugin and one on a server it reads; a plugin on an own server; a plugin it reads; a lost device
    [InlineData(CleosPhone, "plugin", "get_plugin", CleosPlugin, EmilsPlugin)]
    [InlineData(AnnasPhone, "plugin", "get_plugin", CleosPlugin)]
    [InlineData(DansPanel, "plugin", "get_plugin", CleosPlugin)]
    [InlineData(AnnasLostPhone, "plugin", "get_plugin")]
    // the owner of the group sees every run of it, a participant and an author their own, another member none
    [InlineData(AnnasPhone, "agent_run", "get_agent_run", BensRun, EmilsRun)]
    [InlineData(CleosPhone, "agent_run", "get_agent_run", BensRun, EmilsRun)]
    [InlineData(BensPhone, "agent_run", "get_agent_run", BensRun)]
    [InlineData(DansPhone, "agent_run", "get_agent_run")]
    [InlineData(AnnasPanel, "agent_run", "get_agent_run")]
    // the same objects, but another question: what may it remove
    [InlineData(CleosPanel, "plugin", "remove_plugin", CleosPlugin)]
    [InlineData(CleosPhone, "plugin", "remove_plugin")]
    public async Task CallerGetsOnlyTheObjectsItHasThePermissionOn(string caller, string resource, string permission, params string[] objects)
    {
        Assert.Equal(objects, await world.ListAsync(caller, new(resource), permission));
    }
}
