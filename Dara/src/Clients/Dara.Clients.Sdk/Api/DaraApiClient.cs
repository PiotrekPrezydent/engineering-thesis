using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Sdk.Api;

// the http api of a client (client token): every command and query of the client, one method per endpoint; the hub
// only brings signals. The token provider refreshes the token when it expires (the session of the app)
public class DaraApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly Func<Task<string?>> _accessTokenProvider;

    // the http client has the base address of the server
    public DaraApiClient(HttpClient http, Func<Task<string?>> accessTokenProvider)
    {
        _http = http;
        _accessTokenProvider = accessTokenProvider;
    }

    // a text in the channel Agent is a prompt
    public Task SendGroupMessageAsync(Guid groupId, string text, string channel = MessageChannels.Chat, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, GroupRoutes.Messages(groupId), new SendGroupMessageRequest(channel, text), cancellationToken);
    }

    // null for a missing run and for a run the caller may not read
    public Task<AgentRunResponse?> GetAgentRunAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return GetOrNullAsync<AgentRunResponse>(AgentRunRoutes.AgentRun(agentRunId), cancellationToken);
    }

    public Task ApproveExecutionPlanAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, AgentRunRoutes.Approve(agentRunId), null, cancellationToken);
    }

    public Task RejectExecutionPlanAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, AgentRunRoutes.Reject(agentRunId), null, cancellationToken);
    }

    // the author stops an approved plan, steps not sent yet never run
    public Task CancelAgentRunAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, AgentRunRoutes.Cancel(agentRunId), null, cancellationToken);
    }

    public async Task<ClientResponse> GetCurrentClientAsync(CancellationToken cancellationToken = default)
    {
        return (await GetOrNullAsync<ClientResponse>(ClientRoutes.Me, cancellationToken))!;
    }

    // the installations of this client with the target and the installed release and the methods it may run
    public async Task<IReadOnlyList<ManifestEntryResponse>> GetManifestAsync(CancellationToken cancellationToken = default)
    {
        return (await GetOrNullAsync<ListResponse<ManifestEntryResponse>>(InstallationRoutes.Manifest, cancellationToken))!.Items;
    }

    // the file of a release of this client by its hash (the target or the confirmed one); null when the server gives none
    public async Task<byte[]?> DownloadPluginFileAsync(string hash, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(HttpMethod.Get, PluginFileRoutes.File(hash), null, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        await EnsureAsync(response, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    // the client loaded the target release with this hash
    public Task ConfirmInstallationAsync(Guid installationId, ConfirmInstallationRequest request, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, InstallationRoutes.Confirm(installationId), request, cancellationToken);
    }

    // the target release could not be downloaded, checked or loaded
    public Task ReportInstallationFailureAsync(Guid installationId, ReportInstallationFailureRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, InstallationRoutes.Failure(installationId), request, cancellationToken);
    }

    // the tool calls that wait for this client, the oldest first
    public async Task<IReadOnlyList<AssignedToolCallResponse>> GetAssignedToolCallsAsync(CancellationToken cancellationToken = default)
    {
        return (await GetOrNullAsync<ListResponse<AssignedToolCallResponse>>(ToolCallRoutes.Assigned, cancellationToken))!.Items;
    }

    // the end of a tool call this client ran
    public Task ReportToolCallResultAsync(Guid toolCallId, ReportToolCallResultRequest result, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, ToolCallRoutes.Result(toolCallId), result, cancellationToken);
    }

    // the client ran nothing (an unknown or disabled method)
    public Task RejectToolCallAsync(Guid toolCallId, RejectToolCallRequest request, CancellationToken cancellationToken = default)
    {
        return SendAsync(HttpMethod.Post, ToolCallRoutes.Reject(toolCallId), request, cancellationToken);
    }

    protected async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await SendRawAsync(method, path, body, cancellationToken);
        await EnsureAsync(response, cancellationToken);
    }

    private async Task<T?> GetOrNullAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await SendRawAsync(HttpMethod.Get, path, null, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return default;

        await EnsureAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _accessTokenProvider());
        if (body != null)
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);

        return await _http.SendAsync(request, cancellationToken);
    }

    private static async Task EnsureAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        string? code = null, rule = null, detail = null;
        if (response.Content.Headers.ContentLength is not 0)
        {
            try
            {
                using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                code = Text(problem.RootElement, ProblemFields.Code);
                rule = Text(problem.RootElement, ProblemFields.Rule);
                detail = Text(problem.RootElement, "detail");
            }
            catch (JsonException)
            {
                // no problem details, the status says enough
            }
        }

        throw new DaraApiException(response.StatusCode, code, rule, detail);
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
