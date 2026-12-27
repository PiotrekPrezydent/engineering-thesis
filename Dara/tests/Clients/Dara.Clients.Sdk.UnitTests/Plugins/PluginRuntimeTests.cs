using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

// one new release on a stub of the server and an executor that fails on its first load
public sealed class PluginRuntimeTests : IDisposable
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly TemporaryFolder _folder = new();
    private readonly PluginServer _server = new();

    public static TheoryData<string> FailuresOfTheComputer => ["too slow", "locked file", "no access"];

    [Theory]
    [MemberData(nameof(FailuresOfTheComputer))]
    public async Task ReleaseThisComputerCouldNotLoadNowIsLoadedOnTheNextTry(string failure)
    {
        await using var runtime = await RuntimeAsync(failure switch
        {
            "too slow" => new TimeoutException("the process did not load the release"),
            "locked file" => new IOException("the file is used by another process"),
            _ => new UnauthorizedAccessException("access denied")
        });

        await SyncAsync(runtime);
        Assert.Equal(InstallationLoadState.Failed, Assert.Single(runtime.Installations).State);
        await SyncAsync(runtime);

        Assert.Equal(InstallationLoadState.Loaded, Assert.Single(runtime.Installations).State);
        Assert.Equal(0, _server.Failures);
    }

    [Fact]
    public async Task BrokenReleaseIsReportedOnceAndNotLoadedAgain()
    {
        await using var runtime = await RuntimeAsync(new BadImageFormatException("not a plugin"));

        await SyncAsync(runtime);
        await SyncAsync(runtime);

        Assert.Equal(InstallationLoadState.Failed, Assert.Single(runtime.Installations).State);
        Assert.Equal(1, _server.Failures);
    }

    public void Dispose() => _folder.Dispose();

    private static async Task SyncAsync(PluginRuntime runtime)
    {
        runtime.RequestSync();
        await runtime.WhenIdleAsync(Token);
    }

    private async Task<PluginRuntime> RuntimeAsync(Exception firstLoad)
    {
        var http = new HttpClient(_server) { BaseAddress = new Uri("http://dara.test") };
        var session = new ClientSession(http, new FileClientStateStore(_folder.Path), NullLogger<ClientSession>.Instance);
        Assert.True((await session.LoginAsync("code", Token)).Succeeded);
        var executor = new FailingOnceExecutor(firstLoad);
        return new PluginRuntime(new DaraApi(new DaraHttpClient(http, session)), new PluginFileStore(_folder.Path), PluginExecutionMode.InProcess,
            (_, _) => executor, _ => { }, () => { }, NullLogger<PluginRuntime>.Instance);
    }

    private sealed class FailingOnceExecutor(Exception firstLoad) : IPluginExecutor
    {
        private Exception? _next = firstLoad;

        public Task<IReadOnlyDictionary<string, string>> LoadAsync(PluginRelease release, CancellationToken cancellationToken)
        {
            return Interlocked.Exchange(ref _next, null) is { } failure
                ? Task.FromException<IReadOnlyDictionary<string, string>>(failure)
                : Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
        }

        public Task<FunctionOutcome> InvokeAsync(FunctionInvocation invocation, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UnloadAsync() => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    // a manifest with one installation, its file and the answers of the client; any other request is a mistake
    private sealed class PluginServer : HttpMessageHandler
    {
        private static readonly byte[] File = [1, 2, 3];
        private static readonly Guid InstallationId = Guid.NewGuid();
        private static readonly Guid ReleaseId = Guid.NewGuid();

        private bool _isConfirmed;

        public int Failures { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(Answer(request.RequestUri!.AbsolutePath));
        }

        private HttpResponseMessage Answer(string path)
        {
            var hash = PluginFileStore.Hash(File);
            if (path == AuthRoutes.ClientLogin)
                return Json(new AuthTokensResponse("access", DateTime.MaxValue, "refresh", DateTime.MaxValue, Guid.NewGuid(), Guid.NewGuid()));
            if (path == InstallationRoutes.Manifest)
                return Json(new ListResponse<ManifestEntryResponse>([new ManifestEntryResponse(InstallationId, "Sample", ReleaseId, hash,
                    _isConfirmed ? ReleaseId : null, _isConfirmed ? hash : null, [])]));
            if (path == PluginFileRoutes.File(hash))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(File) };

            if (path == InstallationRoutes.Confirm(InstallationId))
                _isConfirmed = true;
            else if (path == InstallationRoutes.Failure(InstallationId))
                Failures++;
            else
                throw new InvalidOperationException($"the test does not expect {path}");
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static HttpResponseMessage Json<T>(T body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }
}
