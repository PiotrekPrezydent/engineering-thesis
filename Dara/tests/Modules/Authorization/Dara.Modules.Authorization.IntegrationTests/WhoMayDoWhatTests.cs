using Dara.Modules.Authorization.Application.Access.Queries.Dtos;
using Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;
using static Dara.Modules.Authorization.IntegrationTests.AccessWorld;

namespace Dara.Modules.Authorization.IntegrationTests;

// the rights of the whole system as a table: who has the permission on the object, and so nobody else of the world has it.
// The rows say what the system promises; when one fails, the rule of the module is wrong, not the row
public class WhoMayDoWhatTests(AccessWorld world) : IClassFixture<AccessWorld>
{
    private static readonly (string Object, string Permission, string[] Who)[] Table =
    [
        // every client of an account reads it, only the panel manages it; a revoked client has nothing any more
        (Anna, "get_user", [AnnasPanel, AnnasPhone, AnnasLaptop]),
        (Anna, "manage_user", [AnnasPanel]),
        (Anna, "change_user_email", [AnnasPanel]),
        (Anna, "change_user_password", [AnnasPanel]),
        (Anna, "create_client_registration_code", [AnnasPanel]),

        // a device: the whole account sees it, the panel acts for it and manages it, another device does not
        (AnnasPhone, "get_client", [AnnasPanel, AnnasPhone, AnnasLaptop]),
        (AnnasPhone, "act_as_client", [AnnasPanel, AnnasPhone]),
        (AnnasPhone, "rename_client", [AnnasPanel]),
        (AnnasPhone, "revoke_client", [AnnasPanel]),
        (AnnasPhone, "create_client_login_code", [AnnasPanel]),

        // the panel itself: no device acts for it or sees it, and nobody renames or revokes it, not even itself
        (AnnasPanel, "get_client", [AnnasPanel]),
        (AnnasPanel, "act_as_client", [AnnasPanel]),
        (AnnasPanel, "rename_client", []),
        (AnnasPanel, "revoke_client", []),
        (AnnasPanel, "create_client_login_code", []),

        // a revoked device leaves its account; it is still itself, but it has no session to ask with
        (AnnasLostPhone, "get_client", [AnnasLostPhone]),
        (AnnasLostPhone, "act_as_client", [AnnasLostPhone]),
        (AnnasLostPhone, "rename_client", []),
        (AnnasLostPhone, "revoke_client", []),
        (AnnasLostPhone, "create_client_login_code", []),

        // the members use the group and its owner manages it. A member is a client, not an account: the panel and the laptop
        // of the owner are strangers, and so is the phone that left
        (AnnasGroup, "get_group", [AnnasPhone, BensPhone, CleosPhone, DansPhone]),
        (AnnasGroup, "get_group_messages", [AnnasPhone, BensPhone, CleosPhone, DansPhone]),
        (AnnasGroup, "get_group_agent_settings", [AnnasPhone, BensPhone, CleosPhone, DansPhone]),
        (AnnasGroup, "get_group_member_tools", [AnnasPhone, BensPhone, CleosPhone, DansPhone]),
        (AnnasGroup, "send_group_message", [AnnasPhone, BensPhone, CleosPhone, DansPhone]),
        (AnnasGroup, "leave_group", [AnnasPhone, BensPhone, CleosPhone, DansPhone]),
        (AnnasGroup, "remove_group_member", [AnnasPhone]),
        (AnnasGroup, "regenerate_group_join_code", [AnnasPhone]),
        (AnnasGroup, "rename_group", [AnnasPhone]),
        (AnnasGroup, "configure_group_agent", [AnnasPhone]),
        (AnnasGroup, "delete_group", [AnnasPhone]),

        // the owner of one group is a stranger in another
        (BensGroup, "get_group", [BensPhone]),
        (BensGroup, "delete_group", [BensPhone]),

        // a run: its author, the members whose tools it uses and the owner of the group see it, another member does not.
        // Only the author decides about the plan, the owner of the group can only stop it
        (BensRun, "get_agent_run", [AnnasPhone, BensPhone, CleosPhone]),
        (BensRun, "decide_agent_run_plan", [BensPhone]),
        (BensRun, "cancel_agent_run", [AnnasPhone, BensPhone]),

        // an author that left the group sees and stops the run, but does not decide any more
        (EmilsRun, "get_agent_run", [AnnasPhone, CleosPhone, EmilsPhone]),
        (EmilsRun, "decide_agent_run_plan", []),
        (EmilsRun, "cancel_agent_run", [AnnasPhone, EmilsPhone]),

        // a call of a tool: its device and everybody who sees the run
        (CleosCall, "get_member_tool_call", [AnnasPhone, BensPhone, CleosPhone]),
        (DansCall, "get_member_tool_call", [DansPhone]),

        // a storage server belongs to an account: its clients and the accounts of its readers see it, the panel of the
        // owner manages it
        (AnnasServer, "get_storage_server", [AnnasPanel, AnnasPhone, AnnasLaptop, BensPanel, BensPhone]),
        (AnnasServer, "store_plugin", [AnnasPanel]),
        (AnnasServer, "change_storage_server", [AnnasPanel]),
        (AnnasServer, "remove_storage_server", [AnnasPanel]),
        (AnnasServer, "grant_storage_server_reader", [AnnasPanel]),

        // a plugin on the server of another account: who sees the server sees and installs the plugin, the owner of the
        // server may also remove it, but never publishes code for the devices of others
        (CleosPlugin, "get_plugin",
            [AnnasPanel, AnnasPhone, AnnasLaptop, BensPanel, BensPhone, CleosPanel, CleosPhone, DansPanel, DansPhone]),
        (CleosPlugin, "install_plugin",
            [AnnasPanel, AnnasPhone, AnnasLaptop, BensPanel, BensPhone, CleosPanel, CleosPhone, DansPanel, DansPhone]),
        (CleosPlugin, "change_plugin", [CleosPanel]),
        (CleosPlugin, "change_plugin_documentation", [CleosPanel]),
        (CleosPlugin, "publish_plugin_release", [CleosPanel]),
        (CleosPlugin, "grant_plugin_reader", [CleosPanel]),
        (CleosPlugin, "remove_plugin", [AnnasPanel, CleosPanel]),

        // a reader of the server sees the plugin of its owner and changes nothing
        (EmilsPlugin, "get_plugin", [CleosPanel, CleosPhone, EmilsPanel, EmilsPhone]),
        (EmilsPlugin, "remove_plugin", [EmilsPanel]),

        // an installation belongs to its device, the panel changes it only while it acts for the device
        (BensInstallation, "get_plugin_installation", [BensPhone]),
        (BensInstallation, "change_plugin_installation", [BensPhone]),
        (BensInstallation, "remove_plugin_installation", [BensPhone])
    ];

    public static IEnumerable<TheoryDataRow<string, string, string[]>> Rows =>
        Table.Select(row => new TheoryDataRow<string, string, string[]>(row.Object, row.Permission, row.Who));

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task OnlyTheClientsOfTheRowHaveThePermission(string obj, string permission, string[] who)
    {
        Assert.Equal(who, await world.WhoMayAsync(permission, obj));
    }

    // a new permission of a module needs a row, otherwise nobody has said who may have it
    [Fact]
    public async Task EveryPermissionOfTheModulesHasARow()
    {
        var schema = await world.Host.QueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());

        var declared = schema.SelectMany(r => r.Permissions.Select(p => $"{r.Type}.{p.Name}")).Order();
        var described = Table.Select(row => $"{TypeOf(row.Object)}.{row.Permission}").Distinct().Order();

        Assert.Equal(declared, described);
    }
}
