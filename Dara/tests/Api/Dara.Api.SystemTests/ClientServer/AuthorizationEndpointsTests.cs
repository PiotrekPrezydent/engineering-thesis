using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dara.Api.Common.Authentication;
using Dara.Api.Common.Authorization;
using Dara.Modules.Identity.Application;
using Dara.Modules.Plugins.Application;
using Dara.Api.SystemTests.Hosting;
using Dara.Contracts.Auth;
using Dara.Contracts.Authorization;
using Dara.Contracts.Clients;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Dara.Api.SystemTests.ClientServer;

// the mechanism of ADR-0035 on probes of the test host (endpoints and hub methods marked with permissions of Identity)
// and the endpoints of Authorization; the caller is the client of a token or the panel client of the account of the
// panel cookie; access comes from the relations Identity publishes (the panel owns the account and so every client of
// it; a hub client reads the account and acts only as itself) and from additional roles
public class AuthorizationEndpointsTests
{
    private const string ClientProbe = "/test/clients/{clientId}/change-context";
    private const string AccountProbe = "/test/users/{userId}/read";
    private const string BothProbe = "/test/users/{userId}/clients/{clientId}";
    private const string ProbeHubPath = "/test/probe-hub";

    private static void MapProbes(WebApplication app)
    {
        app.MapGet(ClientProbe, () => Results.Ok()).RequirePermission(ClientPermission.ManageAccess, "clientId");
        app.MapGet(AccountProbe, () => Results.Ok()).RequirePermission(UserPermission.Read, "userId");
        app.MapGet(BothProbe, () => Results.Ok())
            .RequirePermission(UserPermission.Read, "userId")
            .RequirePermission(ClientPermission.ManageAccess, "clientId");
        app.MapHub<ProbeHub>(ProbeHubPath).RequireAuthorization(AuthPolicies.Client);
    }

    [Fact]
    public async Task ThePanelOwnsTheAccountAndItsClientsAndAHubClientOnlyActsAsItself()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-alice");
        var panel = await host.SignInAccountAsync("authz-alice");

        var manages = await CheckAsPanelAsync(host, panel, UserPermission.ManageClients.Value, alice.UserId);
        Assert.True(manages.Allowed);
        Assert.EndsWith("#main_panel@caller", manages.Via);
        Assert.True((await CheckAsPanelAsync(host, panel, ClientPermission.ManageAccess.Value, alice.ClientId)).Allowed);
        // the hub client is an authorized client of the account: it reads the account but manages neither it nor itself
        Assert.True((await CheckAsync(host, alice.AccessToken, UserPermission.Read.Value, alice.UserId)).Allowed);
        Assert.False((await CheckAsync(host, alice.AccessToken, UserPermission.ManageClients.Value, alice.UserId)).Allowed);
        Assert.False((await CheckAsync(host, alice.AccessToken, ClientPermission.ManageAccess.Value, alice.ClientId)).Allowed);

        // relations are no additional roles
        Assert.Empty(await GetAsync<List<RoleAssignmentSnapshot>>(host, AuthorizationRoutes.MyAssignments, alice.AccessToken));

        var roles = await GetAsync<List<RoleSnapshot>>(host, AuthorizationRoutes.Roles, alice.AccessToken);
        Assert.Contains(roles, r => r is { Code: "identity.user#main_panel", EntityType: "identity.user", Module: "identity" });
        Assert.Contains(roles, r => r is { Code: "plugins.plugin_collection#owner", EntityType: "plugins.plugin_collection" });
        Assert.Contains(roles, r => r is { Code: "authorization.server#admin", EntityType: "authorization.server" });
    }

    [Fact]
    public async Task AMarkedEndpointAllowsOnlyWhatTheRelationsAndAdditionalRolesOfTheCallerGive()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-owner");
        var bob = await NewClientAsync(host, "authz-guest");
        var panel = await host.SignInAccountAsync("authz-owner");
        var clientProbe = ClientProbe.Replace("{clientId}", alice.ClientId.ToString());
        var accountProbe = AccountProbe.Replace("{userId}", alice.UserId.ToString());
        var bothProbe = BothProbe.Replace("{userId}", alice.UserId.ToString()).Replace("{clientId}", alice.ClientId.ToString());

        Assert.Equal(HttpStatusCode.OK, (await host.SendAsPanelAsync(HttpMethod.Get, clientProbe, panel)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, clientProbe, alice.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, clientProbe, bob.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Get, ClientProbe.Replace("{clientId}", "not-a-guid"), panel),
            HttpStatusCode.BadRequest, AuthorizationErrorCodes.InvalidObjectId);

        // every client of the account reads it (identity.user#authorized_client), a client of another account does not
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsPanelAsync(HttpMethod.Get, accountProbe, panel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Get, accountProbe, alice.AccessToken)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, accountProbe, bob.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);

        // two marks: both are checked
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsPanelAsync(HttpMethod.Get, bothProbe, panel)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, bothProbe, alice.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GrantsAndRevokesOfAdditionalRolesFollowTheAccessOfTheCaller()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-sharer");
        var bob = await NewClientAsync(host, "authz-receiver");
        var panel = await host.SignInAccountAsync("authz-sharer");
        var clientProbe = ClientProbe.Replace("{clientId}", alice.ClientId.ToString());
        var accountProbe = AccountProbe.Replace("{userId}", alice.UserId.ToString());
        var holdAlicesClient = new RoleAssignmentRequest(bob.ClientId, "identity.client#owner", alice.ClientId.ToString());
        var viewAlicesAccount = new RoleAssignmentRequest(bob.ClientId, "identity.user#authorized_client", alice.UserId.ToString());

        // neither bob nor the hub client of alice manages access to that client
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Post, AuthorizationRoutes.Assignments, bob.AccessToken, holdAlicesClient),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Post, AuthorizationRoutes.Assignments, alice.AccessToken, holdAlicesClient),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);

        Assert.Equal(HttpStatusCode.NoContent, (await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Assignments, panel, holdAlicesClient)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Get, clientProbe, bob.AccessToken)).StatusCode);
        var check = await CheckAsync(host, bob.AccessToken, ClientPermission.ManageAccess.Value, alice.ClientId);
        Assert.Equal($"role identity.client#owner on identity.client:{alice.ClientId}", check.Via);
        Assert.Contains(await GetAsync<List<RoleAssignmentSnapshot>>(host, AuthorizationRoutes.MyAssignments, bob.AccessToken),
            a => a is { RoleCode: "identity.client#owner", EntityType: "identity.client" } && a.ObjectId == alice.ClientId.ToString());
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Assignments, panel, holdAlicesClient),
            HttpStatusCode.Conflict, AuthorizationErrorCodes.AlreadyAssigned);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Assignments, panel, holdAlicesClient with { RoleCode = "identity.client#nobody" }),
            HttpStatusCode.NotFound, AuthorizationErrorCodes.RoleNotFound);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Assignments, panel, viewAlicesAccount with { ObjectId = "*" }),
            HttpStatusCode.BadRequest, AuthorizationErrorCodes.GlobalAssignment);

        // the panel of alice lets the client of bob see her account; a viewer manages no access there
        Assert.Equal(HttpStatusCode.NoContent, (await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Assignments, panel, viewAlicesAccount)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Get, accountProbe, bob.AccessToken)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Post, AuthorizationRoutes.Assignments, bob.AccessToken, viewAlicesAccount with { RoleCode = "identity.user#main_panel" }),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);

        Assert.Equal(HttpStatusCode.NoContent, (await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Revoke, panel, holdAlicesClient)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, clientProbe, bob.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Revoke, panel, holdAlicesClient),
            HttpStatusCode.NotFound, AuthorizationErrorCodes.AssignmentNotFound);
    }

    [Fact]
    public async Task ThePanelSharesACollectionThroughAManagedRelationAndTakesItBack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        await NewClientAsync(host, "authz-collector");
        var bob = await NewClientAsync(host, "authz-editor");
        var alicePanel = new PanelTestClient(host, await host.SignInAccountAsync("authz-collector"));
        var bobPanel = await host.SignInAccountAsync("authz-editor");
        var collection = await alicePanel.CreateCollectionAsync("authz-shared");
        var addPlugin = PluginCollectionPermission.AddPlugin.Value;
        var authorized = new RelationRequest(PluginsAccessControl.PluginCollection, collection.ToString(), PluginCollectionRelation.Authorized.Value,
            IdentityAccessControl.User, bob.UserId.ToString());

        // bob may not share a collection of alice; a subscription is a fact of Plugins, not a relation of the api
        Assert.False((await CheckAsPanelAsync(host, bobPanel, addPlugin, collection)).Allowed);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Relations, bobPanel, authorized),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations,
            authorized with { Relation = PluginCollectionRelation.Subscriber.Value }), HttpStatusCode.BadRequest, AuthorizationErrorCodes.RelationNotManaged);

        // the panel of bob adds plugins, every client of his account only reads the collection
        Assert.Equal(HttpStatusCode.NoContent, (await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations, authorized)).StatusCode);
        Assert.True((await CheckAsPanelAsync(host, bobPanel, addPlugin, collection)).Allowed);
        Assert.True((await CheckAsync(host, bob.AccessToken, PluginCollectionPermission.Read.Value, collection)).Allowed);
        Assert.False((await CheckAsync(host, bob.AccessToken, addPlugin, collection)).Allowed);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations, authorized),
            HttpStatusCode.Conflict, AuthorizationErrorCodes.AlreadyRelated);

        Assert.Equal(HttpStatusCode.NoContent, (await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.RevokeRelation, authorized)).StatusCode);
        Assert.False((await CheckAsPanelAsync(host, bobPanel, addPlugin, collection)).Allowed);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.RevokeRelation, authorized),
            HttpStatusCode.NotFound, AuthorizationErrorCodes.RelationNotFound);
    }

    [Fact]
    public async Task AMarkedHubMethodChecksEveryMark()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-hub-owner");
        var bob = await NewClientAsync(host, "authz-hub-guest");
        var panel = await host.SignInAccountAsync("authz-hub-owner");
        var holdAlicesClient = new RoleAssignmentRequest(bob.ClientId, "identity.client#owner", alice.ClientId.ToString());
        Assert.Equal(HttpStatusCode.NoContent, (await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Assignments, panel, holdAlicesClient)).StatusCode);

        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(host.Http.BaseAddress!, ProbeHubPath), options => options.AccessTokenProvider = () => Task.FromResult<string?>(bob.AccessToken))
            .Build();
        await connection.StartAsync(cancellationToken);

        Assert.Equal("ok", await connection.InvokeAsync<string>(nameof(ProbeHub.ManageClientAccess), alice.ClientId, cancellationToken));
        var own = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<string>(nameof(ProbeHub.ManageClientAccess), bob.ClientId, cancellationToken));
        Assert.Contains(AuthorizationErrorCodes.Forbidden, own.Message);

        // the role on the client of alice is no role on her account
        var second = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<string>(nameof(ProbeHub.ReadAccountOf), alice.UserId, alice.ClientId, cancellationToken));
        Assert.Contains(AuthorizationErrorCodes.Forbidden, second.Message);
    }

    [Fact]
    public async Task ARevokedClientLeavesTheGraph()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-revoked");
        var cookie = await host.SignInAccountAsync("authz-revoked");

        var revoked = await host.SendAsPanelAsync(HttpMethod.Post, ClientRoutes.Revoke(alice.ClientId), cookie);
        Assert.True(revoked.IsSuccessStatusCode, $"revoke: {(int)revoked.StatusCode}");

        await ModulesHost.WaitUntilAsync(async () => !(await CheckAsPanelAsync(host, cookie, ClientPermission.Read.Value, alice.ClientId)).Allowed,
            "the panel no longer reaches the revoked client");
        Assert.True((await CheckAsPanelAsync(host, cookie, UserPermission.ManageClients.Value, alice.UserId)).Allowed);
    }

    // an account with one client whose relations from Identity have arrived in Authorization: the panel owns the client
    private static async Task<AuthTokensResponse> NewClientAsync(AppHubTestHost host, string login)
    {
        await host.RegisterAsync(login);
        var tokens = await host.RegisterClientAsync(login);
        var panel = await host.SignInAccountAsync(login);
        await ModulesHost.WaitUntilAsync(async () => (await CheckAsPanelAsync(host, panel, ClientPermission.ManageAccess.Value, tokens.ClientId)).Allowed,
            $"the relations of {login}");
        return tokens;
    }

    private static string CheckPath(string permission, Guid objectId)
    {
        return $"{AuthorizationRoutes.Check}?permission={Uri.EscapeDataString(permission)}&objectId={objectId}";
    }

    private static Task<AccessCheckSnapshot> CheckAsync(AppHubTestHost host, string accessToken, string permission, Guid objectId)
    {
        return GetAsync<AccessCheckSnapshot>(host, CheckPath(permission, objectId), accessToken);
    }

    private static async Task<AccessCheckSnapshot> CheckAsPanelAsync(AppHubTestHost host, string cookie, string permission, Guid objectId)
    {
        return await ReadAsync<AccessCheckSnapshot>(await host.SendAsPanelAsync(HttpMethod.Get, CheckPath(permission, objectId), cookie));
    }

    private static async Task<HttpResponseMessage> SendAsync(AppHubTestHost host, HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body != null)
            request.Content = JsonContent.Create(body);

        return await host.Http.SendAsync(request);
    }

    private static async Task<T> GetAsync<T>(AppHubTestHost host, string path, string accessToken)
    {
        return await ReadAsync<T>(await SendAsync(host, HttpMethod.Get, path, accessToken));
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object?>>();
        Assert.Equal(code, problem!["code"]?.ToString());
    }
}

// a hub of the tests only, so no method of AppHub is marked
public class ProbeHub : Hub
{
    [RequirePermission(typeof(ClientPermission), nameof(ClientPermission.ManageAccess), ObjectIdArgument = "clientId")]
    public string ManageClientAccess(Guid clientId) => "ok";

    [RequirePermission(typeof(ClientPermission), nameof(ClientPermission.ManageAccess), ObjectIdArgument = "clientId")]
    [RequirePermission(typeof(UserPermission), nameof(UserPermission.Read), ObjectIdArgument = "userId")]
    public string ReadAccountOf(Guid userId, Guid clientId) => "ok";
}
