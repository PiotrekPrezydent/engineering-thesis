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

// the checks of the api on probes of the test host (endpoints and hub methods marked with permissions of Identity) and
// the endpoints of Authorization; the caller is the client of a token or the panel client of the account of the panel
// cookie; access comes from the relations Identity publishes (the panel is the main panel of the account and acts for
// every client of it; a hub client reads the account and acts only as itself) and from relations granted through the
// api
public class AuthorizationEndpointsTests
{
    private const string ManageProbe = "/test/users/{userId}/manage";
    private const string AccountProbe = "/test/users/{userId}/read";
    private const string BothProbe = "/test/users/{userId}/clients/{clientId}";
    private const string ProbeHubPath = "/test/probe-hub";

    private static void MapProbes(WebApplication app)
    {
        app.MapGet(ManageProbe, () => Results.Ok()).RequirePermission(UserPermission.Manage, "userId");
        app.MapGet(AccountProbe, () => Results.Ok()).RequirePermission(UserPermission.Read, "userId");
        app.MapGet(BothProbe, () => Results.Ok())
            .RequirePermission(UserPermission.Read, "userId")
            .RequirePermission(ClientPermission.ActAs, "clientId");
        app.MapHub<ProbeHub>(ProbeHubPath).RequireAuthorization(AuthPolicies.Client);
    }

    [Fact]
    public async Task ThePanelActsForTheClientsOfItsAccountAndAHubClientOnlyAsItself()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-alice");
        var panel = await host.SignInAccountAsync("authz-alice");

        var manages = await CheckAsPanelAsync(host, panel, UserPermission.Manage.Value, alice.UserId);
        Assert.True(manages.Allowed);
        Assert.Contains($"identity.user:{alice.UserId}#main_panel@identity.client:", manages.Via);
        var actsAs = await CheckAsPanelAsync(host, panel, ClientPermission.ActAs.Value, alice.ClientId);
        Assert.True(actsAs.Allowed);
        Assert.StartsWith($"identity.client:{alice.ClientId}#account@identity.user:{alice.UserId} > ", actsAs.Via);

        // the hub client is an authorized client of the account: it reads the account but does not manage it
        Assert.True((await CheckAsync(host, alice.AccessToken, UserPermission.Read.Value, alice.UserId)).Allowed);
        Assert.False((await CheckAsync(host, alice.AccessToken, UserPermission.Manage.Value, alice.UserId)).Allowed);
        Assert.EndsWith("is the caller", (await CheckAsync(host, alice.AccessToken, ClientPermission.ActAs.Value, alice.ClientId)).Via);

        var mine = await GetAsync<List<RelationTupleSnapshot>>(host, AuthorizationRoutes.MyRelations, alice.AccessToken);
        Assert.Contains(mine, t => t is { ObjectType: "identity.user", Relation: "authorized_client" } && t.ObjectId == alice.UserId.ToString());

        var schema = await GetAsync<List<AccessResourceSnapshot>>(host, AuthorizationRoutes.Schema, alice.AccessToken);
        Assert.Contains(schema, r => r is { Type: "identity.user", Module: "identity" } && r.Relations.Any(x => x is { Name: "main_panel", SubjectType: "identity.client" }));
        Assert.Contains(schema, r => r.Type == "plugins.plugin_collection" && r.Relations.Any(x => x is { Name: "editor", Grantable: true }));
        Assert.Contains(schema, r => r.Type == "authorization.server");
    }

    [Fact]
    public async Task AMarkedEndpointAllowsOnlyWhatTheRelationsOfTheCallerGive()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-owner");
        var bob = await NewClientAsync(host, "authz-guest");
        var panel = await host.SignInAccountAsync("authz-owner");
        var manageProbe = ManageProbe.Replace("{userId}", alice.UserId.ToString());
        var accountProbe = AccountProbe.Replace("{userId}", alice.UserId.ToString());

        Assert.Equal(HttpStatusCode.OK, (await host.SendAsPanelAsync(HttpMethod.Get, manageProbe, panel)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, manageProbe, alice.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, manageProbe, bob.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Get, ManageProbe.Replace("{userId}", "not-a-guid"), panel),
            HttpStatusCode.BadRequest, AuthorizationErrorCodes.InvalidObjectId);

        // every client of the account reads it (identity.user#authorized_client), a client of another account does not
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsPanelAsync(HttpMethod.Get, accountProbe, panel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Get, accountProbe, alice.AccessToken)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, accountProbe, bob.AccessToken), HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);

        // two marks: both are checked; bob acts as himself but does not read the account of alice
        var both = BothProbe.Replace("{userId}", alice.UserId.ToString());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Get, both.Replace("{clientId}", alice.ClientId.ToString()), alice.AccessToken)).StatusCode);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, both.Replace("{clientId}", bob.ClientId.ToString()), bob.AccessToken),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await SendAsync(host, HttpMethod.Get, both.Replace("{clientId}", bob.ClientId.ToString()), alice.AccessToken),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
    }

    [Fact]
    public async Task ThePanelSharesACollectionThroughAGrantableRelationAndTakesItBack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-collector");
        var bob = await NewClientAsync(host, "authz-editor");
        var alicePanel = new PanelTestClient(host, await host.SignInAccountAsync("authz-collector"));
        var bobPanel = await host.SignInAccountAsync("authz-editor");
        var collection = await alicePanel.CreateCollectionAsync("authz-shared");
        var addPlugin = PluginCollectionPermission.AddPlugin.Value;
        var editor = new RelationRequest(PluginsAccessControl.PluginCollection, collection.ToString(), PluginCollectionRelation.Editor.Value,
            IdentityAccessControl.User, bob.UserId.ToString());

        // bob may not share a collection of alice; a subscription and the relations of an account are facts of their
        // modules, not relations of the api
        Assert.False((await CheckAsPanelAsync(host, bobPanel, addPlugin, collection)).Allowed);
        await AssertProblemAsync(await host.SendAsPanelAsync(HttpMethod.Post, AuthorizationRoutes.Relations, bobPanel, editor),
            HttpStatusCode.Forbidden, AuthorizationErrorCodes.Forbidden);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations,
            editor with { Relation = PluginCollectionRelation.Subscriber.Value }), HttpStatusCode.BadRequest, AuthorizationErrorCodes.RelationNotGrantable);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations,
                new RelationRequest(IdentityAccessControl.User, alice.UserId.ToString(), UserRelation.AuthorizedClient.Value, IdentityAccessControl.Client,
                    bob.ClientId.ToString())),
            HttpStatusCode.BadRequest, AuthorizationErrorCodes.RelationNotGrantable);

        // the panel of bob adds plugins, every client of his account only reads the collection
        Assert.Equal(HttpStatusCode.NoContent, (await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations, editor)).StatusCode);
        Assert.True((await CheckAsPanelAsync(host, bobPanel, addPlugin, collection)).Allowed);
        Assert.True((await CheckAsync(host, bob.AccessToken, PluginCollectionPermission.Read.Value, collection)).Allowed);
        Assert.False((await CheckAsync(host, bob.AccessToken, addPlugin, collection)).Allowed);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.Relations, editor),
            HttpStatusCode.Conflict, AuthorizationErrorCodes.AlreadyRelated);

        Assert.Equal(HttpStatusCode.NoContent, (await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.RevokeRelation, editor)).StatusCode);
        Assert.False((await CheckAsPanelAsync(host, bobPanel, addPlugin, collection)).Allowed);
        await AssertProblemAsync(await alicePanel.SendAsync(HttpMethod.Post, AuthorizationRoutes.RevokeRelation, editor),
            HttpStatusCode.NotFound, AuthorizationErrorCodes.RelationNotFound);
    }

    [Fact]
    public async Task AMarkedHubMethodChecksEveryMark()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: MapProbes);
        var alice = await NewClientAsync(host, "authz-hub-owner");
        var bob = await NewClientAsync(host, "authz-hub-guest");

        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(host.Http.BaseAddress!, ProbeHubPath), options => options.AccessTokenProvider = () => Task.FromResult<string?>(bob.AccessToken))
            .Build();
        await connection.StartAsync(cancellationToken);

        Assert.Equal("ok", await connection.InvokeAsync<string>(nameof(ProbeHub.ActAs), bob.ClientId, cancellationToken));
        var other = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<string>(nameof(ProbeHub.ActAs), alice.ClientId, cancellationToken));
        Assert.Contains(AuthorizationErrorCodes.Forbidden, other.Message);

        // bob acts as himself, but the account of alice is not his to read
        Assert.Equal("ok", await connection.InvokeAsync<string>(nameof(ProbeHub.ReadAccountOf), bob.UserId, bob.ClientId, cancellationToken));
        var second = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<string>(nameof(ProbeHub.ReadAccountOf), alice.UserId, bob.ClientId, cancellationToken));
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
        Assert.True((await CheckAsPanelAsync(host, cookie, UserPermission.Manage.Value, alice.UserId)).Allowed);
    }
    // an account with one client whose relations from Identity have arrived in Authorization: the panel acts for the client
    private static async Task<AuthTokensResponse> NewClientAsync(AppHubTestHost host, string login)
    {
        await host.RegisterAsync(login);
        var tokens = await host.RegisterClientAsync(login);
        var panel = await host.SignInAccountAsync(login);
        await ModulesHost.WaitUntilAsync(async () => (await CheckAsPanelAsync(host, panel, ClientPermission.ActAs.Value, tokens.ClientId)).Allowed,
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
    [RequirePermission(typeof(ClientPermission), nameof(ClientPermission.ActAs), ObjectIdArgument = "clientId")]
    public string ActAs(Guid clientId) => "ok";

    [RequirePermission(typeof(ClientPermission), nameof(ClientPermission.ActAs), ObjectIdArgument = "clientId")]
    [RequirePermission(typeof(UserPermission), nameof(UserPermission.Read), ObjectIdArgument = "userId")]
    public string ReadAccountOf(Guid userId, Guid clientId) => "ok";
}