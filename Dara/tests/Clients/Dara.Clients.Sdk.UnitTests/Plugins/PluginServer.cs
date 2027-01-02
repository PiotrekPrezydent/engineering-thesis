using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

// the server of one client: a manifest with one installation, its file, the assigned tool calls and what the client
// answers; any other request is a mistake
internal sealed class PluginServer : HttpMessageHandler
{
    public const string MethodKey = "Sample.Work";

    private static readonly byte[] File = [1, 2, 3];

    private readonly Guid _releaseId = Guid.NewGuid();
    private readonly ConcurrentQueue<(string Path, HttpStatusCode Status)> _refusals = new();
    private readonly ConcurrentDictionary<Guid, AssignedToolCallResponse> _calls = new();
    private (TaskCompletionSource Came, Task Release)? _hold;

    public Guid InstallationId { get; } = Guid.NewGuid();

    public bool IsConfirmed { get; set; }

    // how often the client said that the release does not work
    public int Failures { get; private set; }
    public bool HasFailed { get; private set; }

    public ConcurrentDictionary<Guid, ReportToolCallResultRequest> Results { get; } = new();
    public ConcurrentDictionary<Guid, string> Rejections { get; } = new();

    // the next request of this path is refused
    public void RefuseOnce(string path, HttpStatusCode status = HttpStatusCode.InternalServerError) => _refusals.Enqueue((path, status));

    // the next list of the calls is made, but waits for the release; the task ends when the list is made
    public Task HoldCallsOnce(Task release)
    {
        var came = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _hold = (came, release);
        return came.Task;
    }

    public Guid Assign(string methodKey = MethodKey)
    {
        var call = new AssignedToolCallResponse(Guid.NewGuid(), Guid.NewGuid(), InstallationId, methodKey, "{}");
        _calls[call.ToolCallId] = call;
        return call.ToolCallId;
    }

    // the api of a client that is signed in, its session is in the folder
    public async Task<DaraApi> SignInAsync(string folder)
    {
        var http = new HttpClient(this) { BaseAddress = new Uri("http://dara.test") };
        var session = new ClientSession(http, new FileClientStateStore(folder), NullLogger<ClientSession>.Instance);
        Assert.True((await session.LoginAsync("code", TestContext.Current.CancellationToken)).Succeeded);
        return new DaraApi(new DaraHttpClient(http, session));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (_refusals.TryPeek(out var refusal) && refusal.Path == path && _refusals.TryDequeue(out _))
            return new HttpResponseMessage(refusal.Status);

        var hash = PluginFileStore.Hash(File);
        if (path == AuthRoutes.ClientLogin || path == AuthRoutes.Refresh)
            return Json(new AuthTokensResponse("access", DateTime.MaxValue, "refresh", DateTime.MaxValue, Guid.NewGuid(), Guid.NewGuid()));
        if (path == InstallationRoutes.Manifest)
            return Json(new ListResponse<ManifestEntryResponse>([new ManifestEntryResponse(InstallationId, "Sample", _releaseId, hash,
                IsConfirmed ? _releaseId : null, IsConfirmed ? hash : null, HasFailed,
                IsConfirmed ? [new ManifestMethodResponse(MethodKey, "Sample", "Work", [], [])] : [])]));
        if (path == PluginFileRoutes.File(hash))
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(File) };
        if (path == ToolCallRoutes.Assigned)
        {
            var assigned = Json(new ListResponse<AssignedToolCallResponse>([.. _calls.Values]));
            if (_hold is { } hold)
            {
                _hold = null;
                hold.Came.SetResult();
                await hold.Release.WaitAsync(cancellationToken);
            }

            return assigned;
        }

        if (path == InstallationRoutes.Confirm(InstallationId))
            (IsConfirmed, HasFailed) = (true, false);
        else if (path == InstallationRoutes.Failure(InstallationId))
            (Failures, HasFailed) = (Failures + 1, true);
        else if (_calls.Keys.FirstOrDefault(id => path == ToolCallRoutes.Result(id)) is var answered && _calls.TryRemove(answered, out _))
            Results[answered] = (await request.Content!.ReadFromJsonAsync<ReportToolCallResultRequest>(cancellationToken))!;
        else if (_calls.Keys.FirstOrDefault(id => path == ToolCallRoutes.Reject(id)) is var rejected && _calls.TryRemove(rejected, out _))
            Rejections[rejected] = (await request.Content!.ReadFromJsonAsync<RejectToolCallRequest>(cancellationToken))!.Reason;
        else
            throw new InvalidOperationException($"the test does not expect {path}");
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private static HttpResponseMessage Json<T>(T body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
}
