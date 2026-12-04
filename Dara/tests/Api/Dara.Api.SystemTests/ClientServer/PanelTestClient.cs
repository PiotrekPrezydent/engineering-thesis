using Dara.Modules.Plugins.Application;
using System.Net.Http.Json;
using System.Text.Json;
using Dara.Api.Common.Authentication;
using Dara.Contracts.Account;
using Dara.Api.SystemTests.Hosting;
using Dara.Contracts.Authorization;
using Dara.Contracts.Groups;
using Dara.Contracts.Orchestration;
using Dara.Contracts.Plugins;
using Dara.Contracts.StateSnapshots;

namespace Dara.Api.SystemTests.ClientServer;

// the account panel of one account (its session cookie), with the endpoints of groups, agent settings and plugins;
// the answers stay raw, so a test checks the status and the problem details itself
public class PanelTestClient
{
    private readonly AppHubTestHost _host;

    public string Cookie { get; }

    public PanelTestClient(AppHubTestHost host, string cookie)
    {
        _host = host;
        Cookie = cookie;
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null)
    {
        return _host.SendAsPanelAsync(method, path, Cookie, body);
    }

    // the relations reach Authorization through the outbox after the save (ADR-0035): wait until the panel holds the
    // permission on the entity
    public async Task WaitUntilAllowedAsync(string permission, Guid objectId)
    {
        var path = $"{AuthorizationRoutes.Check}?permission={Uri.EscapeDataString(permission)}&objectId={objectId}";
        await ModulesHost.WaitUntilAsync(async () =>
        {
            var response = await SendAsync(HttpMethod.Get, path);
            return response.IsSuccessStatusCode && (await response.Content.ReadFromJsonAsync<AccessCheckSnapshot>())!.Allowed;
        }, $"the panel may {permission} on {objectId}");
    }

    public async Task<CreateGroupResponse> CreateGroupAsync(string name, Guid ownerClientId)
    {
        var response = await SendAsync(HttpMethod.Post, GroupRoutes.AccountGroups, new CreateGroupRequest(name, ownerClientId));
        await AppHubTestHost.EnsureAsync(response, $"group {name}");
        return (await response.Content.ReadFromJsonAsync<CreateGroupResponse>())!;
    }

    public Task<HttpResponseMessage> JoinGroupAsync(Guid clientId, Guid groupId, string joinCode)
    {
        return SendAsync(HttpMethod.Post, GroupRoutes.Join(clientId), new JoinGroupRequest(groupId, joinCode));
    }

    public Task<HttpResponseMessage> LeaveGroupAsync(Guid clientId, Guid groupId)
    {
        return SendAsync(HttpMethod.Delete, GroupRoutes.Membership(clientId, groupId));
    }

    public Task<HttpResponseMessage> GetAgentSettingsAsync(Guid groupId)
    {
        return SendAsync(HttpMethod.Get, AgentRunRoutes.AgentSettings(groupId));
    }

    public async Task<GroupAgentSettingsSnapshot> ReadAgentSettingsAsync(Guid groupId)
    {
        var response = await GetAgentSettingsAsync(groupId);
        await AppHubTestHost.EnsureAsync(response, $"agent settings of {groupId}");
        return (await response.Content.ReadFromJsonAsync<GroupAgentSettingsSnapshot>())!;
    }

    public Task<HttpResponseMessage> EditPromptPrefixAsync(Guid groupId, string prefix)
    {
        return SendAsync(HttpMethod.Put, AgentRunRoutes.PromptPrefix(groupId), new EditPromptMessagePrefixRequest(prefix));
    }

    public Task<HttpResponseMessage> EditProviderAsync(Guid groupId, string provider)
    {
        return SendAsync(HttpMethod.Put, AgentRunRoutes.Provider(groupId), new EditChatClientProviderRequest(provider));
    }

    public Task<HttpResponseMessage> EditModelAsync(Guid groupId, string model)
    {
        return SendAsync(HttpMethod.Put, AgentRunRoutes.Model(groupId), new EditClientModelRequest(model));
    }

    public Task<HttpResponseMessage> EditEndpointAsync(Guid groupId, string? endpoint)
    {
        return SendAsync(HttpMethod.Put, AgentRunRoutes.Endpoint(groupId), new EditEndpointRequest(endpoint));
    }

    public Task<HttpResponseMessage> EditApiKeyAsync(Guid groupId, string apiKey)
    {
        return SendAsync(HttpMethod.Put, AgentRunRoutes.ApiKey(groupId), new EditApiKeyRequest(apiKey));
    }

    // the scripted provider of the test host with a model and a key
    public async Task SetModelAsync(Guid groupId, string provider, string model, string apiKey)
    {
        await AppHubTestHost.EnsureAsync(await EditProviderAsync(groupId, provider), "provider");
        await AppHubTestHost.EnsureAsync(await EditModelAsync(groupId, model), "model");
        await AppHubTestHost.EnsureAsync(await EditApiKeyAsync(groupId, apiKey), "api key");
    }

    public async Task<Guid> CreateCollectionAsync(string name)
    {
        var response = await SendAsync(HttpMethod.Post, PluginRoutes.Collections, new CreateCollectionRequest(name, null));
        await AppHubTestHost.EnsureAsync(response, $"collection {name}");
        var id = (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
        await WaitUntilAllowedAsync(PluginCollectionPermission.AddPlugin.Value, id);
        return id;
    }

    // a plugin file in a collection; a form, so it goes with the antiforgery token of the panel
    public Task<HttpResponseMessage> UploadPluginAsync(Guid collectionId, string name, byte[] file)
    {
        var form = new MultipartFormDataContent { { new StringContent(name), "name" } };
        form.Add(FileContent(file), "file", "plugin.dll");
        return SendFormAsync(PluginRoutes.CollectionPlugins(collectionId), form);
    }

    public Task<HttpResponseMessage> UploadReleaseAsync(Guid pluginId, byte[] file)
    {
        var form = new MultipartFormDataContent();
        form.Add(FileContent(file), "file", "plugin.dll");
        return SendFormAsync(PluginRoutes.Releases(pluginId), form);
    }

    public async Task<Guid> AddPluginAsync(Guid collectionId, string name, byte[] file)
    {
        var response = await UploadPluginAsync(collectionId, name, file);
        await AppHubTestHost.EnsureAsync(response, $"plugin {name}");
        var id = (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
        await WaitUntilAllowedAsync(PluginPermission.Edit.Value, id);
        return id;
    }

    public Task<HttpResponseMessage> GetPluginAsync(Guid pluginId)
    {
        return SendAsync(HttpMethod.Get, PluginRoutes.Plugin(pluginId));
    }

    public Task<HttpResponseMessage> GetAvailablePluginsAsync(Guid clientId)
    {
        return SendAsync(HttpMethod.Get, PluginRoutes.AvailablePlugins(clientId));
    }

    public Task<HttpResponseMessage> GetPluginsAsync(Guid clientId)
    {
        return SendAsync(HttpMethod.Get, PluginRoutes.ClientPlugins(clientId));
    }

    public async Task<IReadOnlyList<InstallationResponse>> ReadInstallationsAsync(Guid clientId)
    {
        var response = await GetPluginsAsync(clientId);
        await AppHubTestHost.EnsureAsync(response, $"installations of {clientId}");
        return (await response.Content.ReadFromJsonAsync<List<InstallationResponse>>())!;
    }

    public Task<HttpResponseMessage> InstallAsync(Guid clientId, Guid pluginId)
    {
        return SendAsync(HttpMethod.Post, PluginRoutes.ClientPlugins(clientId), new InstallPluginRequest(pluginId));
    }

    public Task<HttpResponseMessage> UninstallAsync(Guid clientId, Guid pluginId)
    {
        return SendAsync(HttpMethod.Delete, PluginRoutes.ClientPlugin(clientId, pluginId));
    }

    public Task<HttpResponseMessage> EnableInstallationAsync(Guid clientId, Guid installationId)
    {
        return SendAsync(HttpMethod.Post, PluginRoutes.EnableInstallation(clientId, installationId));
    }

    public Task<HttpResponseMessage> DisableInstallationAsync(Guid clientId, Guid installationId)
    {
        return SendAsync(HttpMethod.Post, PluginRoutes.DisableInstallation(clientId, installationId));
    }

    public Task<HttpResponseMessage> EnableFunctionAsync(Guid clientId, Guid installationId, string functionName)
    {
        return SendAsync(HttpMethod.Post, PluginRoutes.EnableInstallationFunction(clientId, installationId, functionName));
    }

    public Task<HttpResponseMessage> DisableFunctionAsync(Guid clientId, Guid installationId, string functionName)
    {
        return SendAsync(HttpMethod.Post, PluginRoutes.DisableInstallationFunction(clientId, installationId, functionName));
    }

    // the form token is bound to the cookie of the panel, so it is taken with the cookie and sent back with the form
    private async Task<HttpResponseMessage> SendFormAsync(string path, MultipartFormDataContent form)
    {
        var tokenResponse = await SendAsync(HttpMethod.Get, AccountRoutes.Antiforgery);
        await AppHubTestHost.EnsureAsync(tokenResponse, "antiforgery token");
        var token = (await tokenResponse.Content.ReadFromJsonAsync<AntiforgeryTokenResponse>())!;
        var antiforgeryCookies = tokenResponse.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Where(c => !c.StartsWith(AccountCookie.CookieName + "="));

        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = form };
        request.Headers.Add("Cookie", string.Join("; ", antiforgeryCookies.Prepend(Cookie)));
        request.Headers.Add(token.HeaderName ?? "RequestVerificationToken", token.RequestToken);

        return await _host.Http.SendAsync(request);
    }

    private static ByteArrayContent FileContent(byte[] file)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        return content;
    }

    // the problems list of a refused plugin file
    public static async Task<IReadOnlyList<string>> ProblemListAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.TryGetProperty("problems", out var list)
            ? list.EnumerateArray().Select(p => p.GetString()!).ToList()
            : [];
    }

    // the "code", "rule" and "detail" of the problem details of a refused request
    public static async Task<(int Status, string? Code, string? Rule, string? Detail)> ProblemAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(body))
            return ((int)response.StatusCode, null, null, null);

        using var problem = JsonDocument.Parse(body);
        return ((int)response.StatusCode, Text(problem.RootElement, "code"), Text(problem.RootElement, "rule"), Text(problem.RootElement, "detail"));
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
