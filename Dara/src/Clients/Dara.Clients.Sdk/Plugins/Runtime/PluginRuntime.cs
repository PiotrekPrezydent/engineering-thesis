using System.Collections.Frozen;
using System.Net;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Common;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Contracts.Plugins.Responses;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Plugins.Runtime;

// the plugins of this client: a signal of the hub or a new connection starts a synchronization that reads the manifest
// over http, downloads a missing file by its hash, checks it, loads the target release in the executor of its
// installation and confirms it (or reports the failure), and loads the confirmed release whose methods run. The server
// says which release is confirmed, so a synchronization is safe to repeat: nothing is confirmed twice. One runs at a
// time; a signal during one asks for exactly one more. A manifest, a file or an answer that did not get through stops
// only its own installation and is tried again by itself, with growing pauses. Every installation has its own executor: a
// new release reloads it, new settings only change the values of its methods. The map of methods is replaced as a whole,
// so a tool call reads it without a lock
internal sealed class PluginRuntime : IAsyncDisposable
{
    private const int MaxReasonLength = 500;

    private static readonly IReadOnlyDictionary<string, string> NoProblems = new Dictionary<string, string>();

    private static readonly TimeSpan[] RetryPauses =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    private readonly DaraApi _api;
    private readonly PluginFileStore _files;
    private readonly PluginExecutionMode _execution;
    private readonly Func<Guid, string, IPluginExecutor> _createExecutor;
    private readonly Action<DaraClientEvent> _raise;
    private readonly Action _synced;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly CoalescingWork _sync;
    // asks for the next synchronization after one that did not get everything through
    private readonly Timer _retry;
    // a synchronization or a clear, never both
    private readonly SemaphoreSlim _work = new(1, 1);

    // these change only under _work
    private readonly Dictionary<Guid, Installation> _executors = [];
    private readonly Dictionary<(Guid InstallationId, Guid ReleaseId), FailedTarget> _failedTargets = [];
    private int _retries;
    private bool _retryAsked;
    private TimeSpan _retryAfter;

    private volatile FrozenDictionary<(Guid InstallationId, string MethodKey), LoadedFunction> _functions =
        FrozenDictionary<(Guid InstallationId, string MethodKey), LoadedFunction>.Empty;
    private volatile IReadOnlyList<InstallationView> _installations = [];

    // createExecutor gives the executor of one installation (its id and the name of its plugin) in the mode execution;
    // synced runs after every synchronization that read the manifest
    public PluginRuntime(DaraApi api, PluginFileStore files, PluginExecutionMode execution, Func<Guid, string, IPluginExecutor> createExecutor,
        Action<DaraClientEvent> raise, Action synced, ILogger<PluginRuntime> logger)
    {
        _api = api;
        _files = files;
        _execution = execution;
        _createExecutor = createExecutor;
        _raise = raise;
        _synced = synced;
        _logger = logger;
        _sync = new CoalescingWork(SyncAsync, OnSyncFailed, _stop.Token);
        _retry = new Timer(_ => _sync.Request());
    }

    public IReadOnlyList<InstallationView> Installations => _installations;

    // null for a method the manifest does not give (unknown, disabled, removed) or a release that is not loaded
    public LoadedFunction? FindFunction(Guid installationId, string methodKey)
    {
        return _functions.GetValueOrDefault((installationId, methodKey));
    }

    public void RequestSync()
    {
        _sync.Request();
    }

    // the console process of an installation ended too often: the installation shows Failed until a synchronization loads
    // it again
    public void MarkFailed(Guid installationId, string reason)
    {
        _installations = _installations
            .Select(v => v.InstallationId == installationId ? v with { State = InstallationLoadState.Failed, Error = reason } : v)
            .ToList();
    }

    // waits until no synchronization runs or is asked for (a tool call waits for it, a clean stop)
    public Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        return _sync.WhenIdleAsync(cancellationToken);
    }

    // after a sign-out: nothing runs and nothing stays loaded; the files stay for the next session. A synchronization that
    // runs ends first, one asked for later waits
    public async Task ClearAsync()
    {
        await _work.WaitAsync();
        try
        {
            _functions = FrozenDictionary<(Guid InstallationId, string MethodKey), LoadedFunction>.Empty;
            _installations = [];
            foreach (var installation in _executors.Values)
                await DisposeExecutorAsync(installation.Executor);
            _executors.Clear();
            _failedTargets.Clear();
            StopRetries();
        }
        finally
        {
            _work.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        try
        {
            await WhenIdleAsync();
        }
        catch (OperationCanceledException)
        {
        }

        await ClearAsync();
        await _retry.DisposeAsync();
        _stop.Dispose();
    }

    private void OnSyncFailed(Exception e)
    {
        if (e is HttpRequestException or DaraApiException or IOException or TaskCanceledException)
            _logger.LogWarning("The plugins could not be synchronized: {Message}", e.Message);
        else
            _logger.LogError(e, "The synchronization of the plugins failed");

        _raise(new PluginSyncFailed(e.Message));
    }

    private async Task SyncAsync(CancellationToken cancellationToken)
    {
        await _work.WaitAsync(cancellationToken);
        try
        {
            _retryAsked = false;
            _retryAfter = TimeSpan.Zero;
            await SyncManifestAsync(cancellationToken);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            // without a session the next sign-in synchronizes anyway
            if (e is not DaraApiException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
                AskForRetry(e);
            throw;
        }
        finally
        {
            if (_retryAsked && !cancellationToken.IsCancellationRequested)
                ScheduleRetry();
            else
                StopRetries();
            _work.Release();
        }
    }

    private void AskForRetry(Exception cause)
    {
        _retryAsked = true;
        if (cause is DaraApiException { RetryAfter: { } retryAfter } && retryAfter > _retryAfter)
            _retryAfter = retryAfter;
    }

    // a signal of the hub or a new connection does not wait for it
    private void ScheduleRetry()
    {
        var pause = RetryPauses[Math.Min(_retries++, RetryPauses.Length - 1)];
        if (_retryAfter > pause)
            pause = _retryAfter < RetryPauses[^1] ? _retryAfter : RetryPauses[^1];
        _logger.LogInformation("The plugins are synchronized again in {Seconds} s", (int)pause.TotalSeconds);
        _retry.Change(pause, Timeout.InfiniteTimeSpan);
    }

    private void StopRetries()
    {
        _retries = 0;
        _retry.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private async Task SyncManifestAsync(CancellationToken cancellationToken)
    {
        var entries = (await _api.Installations.GetManifestAsync(cancellationToken)).Items;
        var before = _installations.ToDictionary(i => i.InstallationId);
        var functions = new Dictionary<(Guid InstallationId, string MethodKey), LoadedFunction>();
        var views = new List<InstallationView>();
        var assigned = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            assigned.Add(entry.ReleaseHash);
            if (entry.InstalledReleaseHash is { } installedHash)
                assigned.Add(installedHash);

            views.Add(await SyncInstallationAsync(entry, before.GetValueOrDefault(entry.PluginInstallationId)?.Error, functions, cancellationToken));
        }

        _functions = functions.ToFrozenDictionary();
        _installations = views;

        // the executor of a removed installation stops before the files go; a call that runs ends first
        foreach (var gone in _executors.Keys.Where(id => views.All(v => v.InstallationId != id)).ToList())
        {
            _executors.Remove(gone, out var installation);
            await DisposeExecutorAsync(installation!.Executor);
        }

        foreach (var removed in _files.RemoveAllExcept(assigned))
            _logger.LogInformation("Removed the plugin file {File}, no installation uses it", removed);

        foreach (var view in views)
        {
            before.TryGetValue(view.InstallationId, out var old);
            if (view.State == InstallationLoadState.Loaded
                && (old is null || old.State != InstallationLoadState.Loaded || old.InstalledReleaseId != view.InstalledReleaseId
                    || !old.Functions.SequenceEqual(view.Functions)))
            {
                _raise(new PluginLoaded(view.InstallationId, view.PluginName, view.InstalledReleaseId!.Value, view.Functions, _execution));
            }
        }

        foreach (var gone in before.Values.Where(old => views.All(v => v.InstallationId != old.InstallationId)))
            _raise(new PluginRemoved(gone.InstallationId, gone.PluginName));

        _synced();
    }

    // the target first (confirm or report), then the confirmed release with its methods; a failure of one installation
    // does not stop the others. knownError is the error the app heard of before, a retry does not raise it again
    private async Task<InstallationView> SyncInstallationAsync(ManifestEntryResponse entry, string? knownError,
        Dictionary<(Guid InstallationId, string MethodKey), LoadedFunction> functions, CancellationToken cancellationToken)
    {
        if (!_executors.TryGetValue(entry.PluginInstallationId, out var installation))
        {
            installation = new Installation(_createExecutor(entry.PluginInstallationId, entry.PluginName));
            _executors[entry.PluginInstallationId] = installation;
        }

        string? error = null;
        var state = InstallationLoadState.Installing;
        var names = new List<string>();

        if (entry.InstalledReleaseId != entry.ReleaseId)
        {
            if (_failedTargets.TryGetValue((entry.PluginInstallationId, entry.ReleaseId), out var failed))
            {
                if (!failed.IsReported)
                    await ReportFailureAsync(entry, failed, cancellationToken);
                error = $"the target release failed, a new release or a restart tries again: {failed.Error}";
            }
            else
            {
                var (confirmed, failure) = await InstallTargetAsync(entry, installation, knownError, cancellationToken);
                if (confirmed)
                {
                    // the next manifest gives the target as the confirmed release with its methods; a tool call waits for it
                    _sync.Request();
                    return View(entry, InstallationLoadState.Installing, null, names);
                }

                error = failure;
            }

            if (error != null)
                state = InstallationLoadState.Failed;
        }

        if (entry.InstalledReleaseId is { } installedId && entry.InstalledReleaseHash is { } installedHash)
        {
            var (problems, loadError, isTransient) = await LoadAsync(installation, entry, installedHash, entry.Methods, cancellationToken);
            if (loadError != null)
            {
                error = loadError;
                state = InstallationLoadState.Failed;
                if (!isTransient || loadError != knownError)
                    _raise(new PluginFailed(entry.PluginInstallationId, entry.PluginName, installedId, loadError));
            }
            else
            {
                foreach (var method in entry.Methods.Where(m => !problems.ContainsKey(m.MethodKey)))
                {
                    names.Add(method.MethodKey);
                    functions[(entry.PluginInstallationId, method.MethodKey)] = new LoadedFunction(entry.PluginInstallationId, method.MethodKey,
                        entry.PluginName, method.TypeFullName, method.MethodName,
                        method.DefaultValues.ToDictionary(v => v.ParameterName, v => v.ValueJson, StringComparer.Ordinal),
                        method.FixedValues.ToDictionary(v => v.ParameterName, v => v.ValueJson, StringComparer.Ordinal),
                        installation.Executor);
                }

                if (problems.Count > 0)
                {
                    error = string.Join("; ", problems.Values);
                    _raise(new PluginFailed(entry.PluginInstallationId, entry.PluginName, installedId, error));
                }

                // the confirmed release runs while a target waits; a failed target leaves the installation Failed with the
                // methods of the confirmed release still running
                if (entry.InstalledReleaseId == entry.ReleaseId || state != InstallationLoadState.Failed)
                    state = problems.Count == 0 ? InstallationLoadState.Loaded : InstallationLoadState.Failed;
            }
        }

        return View(entry, state, error, names);
    }

    // the target is loaded in the executor of the installation (it has no methods in the manifest before its
    // confirmation); Confirmed when the server took it, otherwise the reason. A file that could not be fetched or a load
    // that took too long is no failure of the release: the server hears nothing and the next synchronization tries again
    private async Task<(bool Confirmed, string? Error)> InstallTargetAsync(ManifestEntryResponse entry, Installation installation,
        string? knownError, CancellationToken cancellationToken)
    {
        var (_, error, isTransient) = await LoadAsync(installation, entry, entry.ReleaseHash, [], cancellationToken);
        if (error != null)
        {
            if (!isTransient || error != knownError)
                _raise(new PluginFailed(entry.PluginInstallationId, entry.PluginName, entry.ReleaseId, error));
            if (!isTransient)
            {
                var failed = new FailedTarget(error);
                _failedTargets[(entry.PluginInstallationId, entry.ReleaseId)] = failed;
                await ReportFailureAsync(entry, failed, cancellationToken);
            }

            return (false, error);
        }

        try
        {
            await _api.Installations.ConfirmAsync(entry.PluginInstallationId, entry.ReleaseId, entry.ReleaseHash, cancellationToken);
            _logger.LogInformation("Confirmed release {ReleaseId} of {Plugin}", entry.ReleaseId, entry.PluginName);
            return (true, null);
        }
        catch (DaraApiException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
        {
            // the installation changed meanwhile (another target, removed); its own signal brings the new state
            _logger.LogInformation("The server took no answer for {Plugin}: {Message}", entry.PluginName, e.Message);
            return (false, null);
        }
        catch (Exception e) when (IsTransient(e, cancellationToken))
        {
            _logger.LogWarning("Release {ReleaseId} of {Plugin} could not be confirmed: {Message}", entry.ReleaseId, entry.PluginName, e.Message);
            AskForRetry(e);
            return (false, null);
        }
    }

    // a report that did not get through goes again with the next synchronization, without loading the release again
    private async Task ReportFailureAsync(ManifestEntryResponse entry, FailedTarget failed, CancellationToken cancellationToken)
    {
        try
        {
            await _api.Installations.ReportFailureAsync(entry.PluginInstallationId, entry.ReleaseId,
                failed.Error.Length > MaxReasonLength ? failed.Error[..MaxReasonLength] : failed.Error, cancellationToken);
            failed.IsReported = true;
        }
        catch (DaraApiException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
        {
            _logger.LogInformation("The server took no answer for {Plugin}: {Message}", entry.PluginName, e.Message);
            failed.IsReported = true;
        }
        catch (Exception e) when (IsTransient(e, cancellationToken))
        {
            _logger.LogWarning("The failure of {Plugin} could not be reported: {Message}", entry.PluginName, e.Message);
            AskForRetry(e);
        }
    }

    // the network, the server or the disk failed, not the release; a stop of the client is none of these
    private static bool IsTransient(Exception e, CancellationToken cancellationToken)
    {
        return !cancellationToken.IsCancellationRequested
            && (e is HttpRequestException or DaraApiException or IOException or UnauthorizedAccessException or OperationCanceledException);
    }

    // the release in the executor of the installation, after its file (the local one when its hash matches, otherwise a
    // download checked against the hash); the problems of the methods, or the reason why the release cannot run, transient
    // when the file could not be fetched or loaded this time
    private async Task<(IReadOnlyDictionary<string, string> Problems, string? Error, bool IsTransient)> LoadAsync(Installation installation,
        ManifestEntryResponse entry, string hash, IReadOnlyList<ManifestMethodResponse> methods, CancellationToken cancellationToken)
    {
        if (installation.LoadedHash != hash)
        {
            string? fileError;
            try
            {
                fileError = await EnsureFileAsync(hash, cancellationToken);
            }
            catch (Exception e) when (IsTransient(e, cancellationToken))
            {
                _logger.LogWarning("The file of {Plugin} could not be fetched: {Message}", entry.PluginName, e.Message);
                AskForRetry(e);
                return (NoProblems, $"the file of the release could not be fetched, trying again: {e.Message}", true);
            }

            if (fileError != null)
                return (NoProblems, fileError, false);
        }

        try
        {
            var problems = await installation.Executor.LoadAsync(
                new PluginRelease(entry.PluginInstallationId, entry.PluginName, hash, _files.PathOf(hash), methods), cancellationToken);
            installation.LoadedHash = hash;
            return (problems, null, false);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested && LoadFailure.IsTransient(e))
        {
            _logger.LogWarning("{Plugin} could not be loaded: {Message}", entry.PluginName, e.Message);
            // the next try checks the file again
            installation.LoadedHash = null;
            AskForRetry(e);
            return (NoProblems, $"the release could not be loaded, trying again: {e.Message}", true);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return (NoProblems, $"the release could not be loaded: {e.Message}", false);
        }
    }

    // null when the file of the release is here with its hash
    private async Task<string?> EnsureFileAsync(string hash, CancellationToken cancellationToken)
    {
        if (!PluginFileStore.IsValidHash(hash))
            return $"{hash} is not a sha-256";

        if (await _files.ReadVerifiedAsync(hash, cancellationToken) != null)
            return null;

        var bytes = await _api.Plugins.DownloadFileAsync(hash, cancellationToken);
        if (bytes is null)
            return "the server has no file for this release";

        if (PluginFileStore.Hash(bytes) != hash)
            return "the downloaded file does not have the hash of the release";

        await _files.SaveAsync(hash, bytes, cancellationToken);
        return null;
    }

    private InstallationView View(ManifestEntryResponse entry, InstallationLoadState state, string? error, IReadOnlyList<string> functions)
    {
        return new InstallationView(entry.PluginInstallationId, entry.PluginName, entry.ReleaseId, entry.InstalledReleaseId, state, error,
            functions, _execution);
    }

    private async Task DisposeExecutorAsync(IPluginExecutor executor)
    {
        try
        {
            await executor.DisposeAsync();
        }
        catch (Exception e)
        {
            _logger.LogWarning("The executor of a plugin did not stop cleanly: {Message}", e.Message);
        }
    }

    // a target that cannot run and whether the server knows it
    private sealed class FailedTarget(string error)
    {
        public string Error { get; } = error;
        public bool IsReported { get; set; }
    }

    // the executor of one installation and the release it has loaded
    private sealed class Installation(IPluginExecutor executor)
    {
        public IPluginExecutor Executor { get; } = executor;
        public string? LoadedHash { get; set; }
    }
}
