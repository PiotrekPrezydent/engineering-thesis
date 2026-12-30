using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Values;
using Dara.Contracts.Plugins.Requests;
using static Dara.Api.IntegrationTests.Routes.Access;

namespace Dara.Api.IntegrationTests.Routes;

// every route of the host with who may use it, written by hand from the design of the api. RouteTableTests compares the
// list with the routes of the running host, so a new route needs a row here before the tests pass again
public static class ApiRoutes
{
    private static readonly (int, string) NotFound = (404, "not_found");

    public static IReadOnlyList<ApiRoute> All { get; } =
    [
        // the pages of the panel; the page itself asks the api with the cookie
        new("GET", "/", Public, _ => "/"),
        new("GET", "/login", Public, _ => "/login"),
        new("GET", "/my/{*path:nonfile}", Public, _ => "/my/groups"),
        new("*", "/my/{*path}", Public, _ => "/my/missing.js"),
        // the framework adds it to a host started from its build output, for a file of the panel added since the build
        new("GET", "/{**path:file}", Session, _ => "/missing.js"),
        new("*", "/health", Public, _ => "/health"),

        new("*", "/app", Session, _ => "/app"),
        new("*", "/app/negotiate", Session, _ => "/app/negotiate?negotiateVersion=1") { AskedWith = "POST" },

        new("POST", "/auth/account/login", Public, _ => "/auth/account/login") { Body = _ => new SignInAccountRequest("nobody", "wrong password") },
        new("POST", "/auth/client/register", Public, _ => "/auth/client/register") { Body = _ => new RegisterClientRequest("wrong", ClientKinds.Basic, null, null) },
        new("POST", "/auth/client/login", Public, _ => "/auth/client/login") { Body = _ => new SignInClientRequest("wrong") },
        new("POST", "/auth/refresh", Public, _ => "/auth/refresh") { Body = _ => new RefreshSessionRequest("wrong") },
        new("POST", "/auth/logout", Session, _ => "/auth/logout"),

        new("GET", "/account", Session, _ => "/account"),
        new("PUT", "/account/email", Session, _ => "/account/email")
        {
            Body = _ => new ChangeAccountEmailRequest(TestHost.Password, "new@example.test"),
            Viewer = w => w.AnnasPhone.Caller
        },
        new("PUT", "/account/password", Panel, _ => "/account/password") { Body = _ => new ChangeAccountPasswordRequest(TestHost.Password, "another good password") },
        new("GET", "/account/antiforgery", Panel, _ => "/account/antiforgery"),

        new("GET", "/clients", Session, _ => "/clients"),
        new("GET", "/clients/me", Session, _ => "/clients/me"),
        new("POST", "/clients/registration-codes", Session, _ => "/clients/registration-codes") { Viewer = w => w.AnnasPhone.Caller },
        new("GET", "/clients/{clientId:guid}", Session, i => $"/clients/{i.Client}") { Stranger = NotFound, Reader = w => w.Anna.Panel },
        new("PATCH", "/clients/{clientId:guid}", Session, i => $"/clients/{i.Client}")
        {
            Body = _ => new RenameClientRequest("Renamed"), Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },
        new("POST", "/clients/{clientId:guid}/revoke", Session, i => $"/clients/{i.Client}/revoke") { Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller },
        new("POST", "/clients/{clientId:guid}/login-codes", Session, i => $"/clients/{i.Client}/login-codes") { Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller },

        new("GET", "/users", Session, _ => "/users"),
        new("GET", "/users/{userId:guid}", Session, i => $"/users/{i.User}") { Stranger = NotFound, Reader = w => w.Anna.Panel },
        new("GET", "/users/{userId:guid}/agent-usage", Session, i => $"/users/{i.User}/agent-usage") { Stranger = NotFound, Reader = w => w.Anna.Panel },
        new("GET", "/users/{userId:guid}/agent-api-keys", Session, i => $"/users/{i.User}/agent-api-keys")
        {
            Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller, Reader = w => w.Anna.Panel
        },
        new("POST", "/users/{userId:guid}/agent-api-keys", Session, i => $"/users/{i.User}/agent-api-keys")
        {
            Body = _ => new AddApiKeyRequest("Second", ScriptModel.Name, "not-a-real-key"), Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },
        new("PATCH", "/users/{userId:guid}/agent-api-keys/{apiKeyId:guid}", Session, i => $"/users/{i.User}/agent-api-keys/{i.ApiKey}")
        {
            Body = _ => new ChangeApiKeyRequest("Renamed", null), Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },
        new("DELETE", "/users/{userId:guid}/agent-api-keys/{apiKeyId:guid}", Session, i => $"/users/{i.User}/agent-api-keys/{i.ApiKey}")
        {
            Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },
        new("GET", "/users/{userId:guid}/agent-configurations", Session, i => $"/users/{i.User}/agent-configurations")
        {
            Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller, Reader = w => w.Anna.Panel
        },
        new("POST", "/users/{userId:guid}/agent-configurations", Session, i => $"/users/{i.User}/agent-configurations")
        {
            Body = _ => Configuration("Second"), Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },
        new("PUT", "/users/{userId:guid}/agent-configurations/{configurationId:guid}", Session, i => $"/users/{i.User}/agent-configurations/{i.Configuration}")
        {
            Body = _ => Configuration("Renamed"), Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },
        new("DELETE", "/users/{userId:guid}/agent-configurations/{configurationId:guid}", Session, i => $"/users/{i.User}/agent-configurations/{i.Configuration}")
        {
            Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller
        },

        new("GET", "/groups", Session, _ => "/groups"),
        new("POST", "/groups", Session, _ => "/groups") { Body = _ => new CreateGroupRequest("New") },
        new("GET", "/groups/{groupId:guid}", Session, i => $"/groups/{i.Group}") { Stranger = NotFound, Reader = w => w.BensPhone.Caller },
        new("PATCH", "/groups/{groupId:guid}", Session, i => $"/groups/{i.Group}")
        {
            Body = _ => new RenameGroupRequest("Renamed"), Stranger = NotFound, Viewer = w => w.BensPhone.Caller
        },
        new("DELETE", "/groups/{groupId:guid}", Session, i => $"/groups/{i.Group}") { Stranger = NotFound, Viewer = w => w.BensPhone.Caller },
        // whoever has the code may join, so a wrong code is the refusal
        new("POST", "/groups/{groupId:guid}/join", Session, i => $"/groups/{i.Group}/join")
        {
            Body = _ => new JoinGroupRequest("wrong"), Stranger = (403, "invalid_join_code"), Missing = NotFound
        },
        new("POST", "/groups/{groupId:guid}/leave", Session, i => $"/groups/{i.Group}/leave") { Stranger = NotFound },
        new("DELETE", "/groups/{groupId:guid}/members/{memberId:guid}", Session, i => $"/groups/{i.Group}/members/{i.Member}")
        {
            Stranger = NotFound, Viewer = w => w.BensPhone.Caller
        },
        new("POST", "/groups/{groupId:guid}/join-code", Session, i => $"/groups/{i.Group}/join-code")
        {
            Body = _ => new RegenerateJoinCodeRequest(null), Stranger = NotFound, Viewer = w => w.BensPhone.Caller
        },
        new("GET", "/groups/{groupId:guid}/messages", Session, i => $"/groups/{i.Group}/messages") { Stranger = NotFound, Reader = w => w.BensPhone.Caller },
        new("POST", "/groups/{groupId:guid}/messages", Session, i => $"/groups/{i.Group}/messages")
        {
            Body = _ => new SendGroupMessageRequest(MessageChannels.Chat, "hello"), Stranger = NotFound
        },
        new("GET", "/groups/{groupId:guid}/agent", Session, i => $"/groups/{i.Group}/agent") { Stranger = NotFound, Reader = w => w.BensPhone.Caller },
        new("PUT", "/groups/{groupId:guid}/agent", Session, i => $"/groups/{i.Group}/agent")
        {
            Body = _ => new ChooseGroupAgentRequest(null), Stranger = NotFound, Viewer = w => w.BensPhone.Caller
        },

        // Ben's phone asked, Anna's phone owns the group and runs the call, her laptop only takes part in it
        new("GET", "/agent-runs", Session, _ => "/agent-runs"),
        new("GET", "/agent-runs/{agentRunId:guid}", Session, i => $"/agent-runs/{i.AgentRun}") { Stranger = NotFound, Reader = w => w.BensPhone.Caller },
        new("POST", "/agent-runs/{agentRunId:guid}/approve", Session, i => $"/agent-runs/{i.AgentRun}/approve") { Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller },
        new("POST", "/agent-runs/{agentRunId:guid}/reject", Session, i => $"/agent-runs/{i.AgentRun}/reject") { Stranger = NotFound, Viewer = w => w.AnnasPhone.Caller },
        new("POST", "/agent-runs/{agentRunId:guid}/cancel", Session, i => $"/agent-runs/{i.AgentRun}/cancel") { Stranger = NotFound, Viewer = w => w.AnnasLaptop.Caller },

        new("GET", "/tool-calls/assigned", Session, _ => "/tool-calls/assigned"),
        new("GET", "/tool-calls/{toolCallId:guid}", Session, i => $"/tool-calls/{i.ToolCall}") { Stranger = NotFound, Reader = w => w.AnnasPhone.Caller },
        new("POST", "/tool-calls/{toolCallId:guid}/result", Session, i => $"/tool-calls/{i.ToolCall}/result")
        {
            Body = _ => new ReportToolCallResultRequest(true, "\"heads\"", null), Stranger = NotFound
        },
        new("POST", "/tool-calls/{toolCallId:guid}/reject", Session, i => $"/tool-calls/{i.ToolCall}/reject")
        {
            Body = _ => new RejectToolCallRequest("no"), Stranger = NotFound
        },

        new("GET", "/storage-servers", Session, _ => "/storage-servers"),
        new("POST", "/storage-servers", Session, _ => "/storage-servers")
        {
            Body = _ => new RegisterStorageServerRequest("New", MemoryFileStorage.TypeName, "http://new.example.test", null)
        },
        new("GET", "/storage-servers/{serverId:guid}", Session, i => $"/storage-servers/{i.Server}") { Stranger = NotFound, Reader = w => w.Ben.Panel },
        new("PATCH", "/storage-servers/{serverId:guid}", Session, i => $"/storage-servers/{i.Server}")
        {
            Body = _ => new ChangeStorageServerRequest("Renamed", null, null), Stranger = NotFound, Viewer = w => w.Ben.Panel
        },
        new("DELETE", "/storage-servers/{serverId:guid}", Session, i => $"/storage-servers/{i.Server}") { Stranger = NotFound, Viewer = w => w.Ben.Panel },
        new("GET", "/storage-servers/{serverId:guid}/scan", Session, i => $"/storage-servers/{i.Server}/scan") { Stranger = NotFound, Viewer = w => w.Ben.Panel },
        new("POST", "/storage-servers/{serverId:guid}/scan", Session, i => $"/storage-servers/{i.Server}/scan") { Stranger = NotFound, Viewer = w => w.Ben.Panel },

        new("GET", "/plugins", Session, _ => "/plugins"),
        new("POST", "/plugins", Session, _ => "/plugins") { Body = _ => SamplePlugin.Form("New") },
        new("GET", "/plugins/{pluginId:guid}", Session, i => $"/plugins/{i.Plugin}") { Stranger = NotFound, Reader = w => w.Ben.Panel },
        new("PATCH", "/plugins/{pluginId:guid}", Session, i => $"/plugins/{i.Plugin}")
        {
            Body = _ => new ChangePluginRequest("Renamed", null), Stranger = NotFound, Viewer = w => w.Ben.Panel
        },
        new("DELETE", "/plugins/{pluginId:guid}", Session, i => $"/plugins/{i.Plugin}") { Stranger = NotFound, Viewer = w => w.Ben.Panel },
        new("POST", "/plugins/{pluginId:guid}/releases", Session, i => $"/plugins/{i.Plugin}/releases")
        {
            Body = _ => SamplePlugin.Release(), Stranger = NotFound, Viewer = w => w.Ben.Panel
        },
        new("PUT", "/plugins/{pluginId:guid}/documentation", Session, i => $"/plugins/{i.Plugin}/documentation")
        {
            Body = _ => new ChangeDocumentationRequest([]), Stranger = NotFound, Viewer = w => w.Ben.Panel
        },
        new("GET", "/plugin-files/{hash:regex(^[0-9a-fA-F]{{64}}$)}", Session, i => $"/plugin-files/{i.FileHash}") { Stranger = NotFound, Reader = w => w.AnnasPhone.Caller },

        new("GET", "/plugin-installations", Session, _ => "/plugin-installations"),
        new("POST", "/plugin-installations", Session, _ => "/plugin-installations") { Body = i => new InstallPluginRequest(i.Plugin), Stranger = NotFound },
        new("GET", "/plugin-installations/manifest", Session, _ => "/plugin-installations/manifest"),
        new("GET", "/plugin-installations/{installationId:guid}", Session, i => $"/plugin-installations/{i.Installation}")
        {
            Stranger = NotFound, Reader = w => w.AnnasPhone.Caller
        },
        new("PATCH", "/plugin-installations/{installationId:guid}", Session, i => $"/plugin-installations/{i.Installation}")
        {
            Body = i => new ChangeInstallationTargetRequest(i.Release, Guid.NewGuid()), Stranger = NotFound
        },
        new("PUT", "/plugin-installations/{installationId:guid}/settings", Session, i => $"/plugin-installations/{i.Installation}/settings")
        {
            Body = _ => new ChangeInstallationSettingsRequest([]), Stranger = NotFound
        },
        new("DELETE", "/plugin-installations/{installationId:guid}", Session, i => $"/plugin-installations/{i.Installation}") { Stranger = NotFound },
        new("POST", "/plugin-installations/{installationId:guid}/confirm", Session, i => $"/plugin-installations/{i.Installation}/confirm")
        {
            Body = i => new ConfirmInstallationRequest(i.Release, i.FileHash), Stranger = NotFound
        },
        new("POST", "/plugin-installations/{installationId:guid}/failure", Session, i => $"/plugin-installations/{i.Installation}/failure")
        {
            Body = i => new ReportInstallationFailureRequest(i.Release, "no space"), Stranger = NotFound
        },

        new("GET", "/authorization/schema", Session, _ => "/authorization/schema"),
        new("GET", "/authorization/me/relations", Session, _ => "/authorization/me/relations"),
        // a question about a right is answered with yes or no, so there is nothing to refuse (ResourceAccessTests)
        new("GET", "/authorization/check", Session, i => AuthorizationRoutes.Check("storage_server", "get_storage_server", i.Server)),
        new("GET", "/authorization/relations", Session, i => AuthorizationRoutes.RelationsOf("storage_server", i.Server))
        {
            Stranger = NotFound, Viewer = w => w.Ben.Panel, Reader = w => w.Anna.Panel
        },
        new("POST", "/authorization/relations", Session, _ => "/authorization/relations")
        {
            Body = i => new GrantRelationRequest("storage_server", i.Server, "reader", "user", i.User),
            Stranger = NotFound, Viewer = w => w.Ben.Panel
        },
        new("DELETE", "/authorization/relations", Session, i => AuthorizationRoutes.RevokeRelation("storage_server", i.Server, "reader", "user", i.User))
        {
            Stranger = NotFound, Viewer = w => w.Ben.Panel
        }
    ];

    private static SaveAgentConfigurationRequest Configuration(string name) => new(name, ScriptModel.Name, ScriptModel.Name, null, null, "");

    // rows of a theory; xunit shows and runs every route alone
    public static TheoryData<string> Names(Func<ApiRoute, bool> filter) => new(All.Where(filter).Select(r => r.ToString()));

    public static ApiRoute Find(string name) => All.Single(r => r.ToString() == name);
}
