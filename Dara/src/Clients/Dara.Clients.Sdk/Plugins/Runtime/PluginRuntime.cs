using System.Collections.Concurrent;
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
// over http and gives every installation its entry. An installation works on its entry by itself, next to the others:
// it downloads a missing file by its hash, checks it, loads the target release in its executor and confirms it (or
// reports the failure), and loads the confirmed release whose methods run. So a slow download holds only its own
// installation. The server says which release is confirmed, so a synchronization is safe to repeat: nothing is
// confirmed twice. One reading of the manifest runs at a time and one work of an installation; a signal during one asks
// for exactly one more. What did not get through is tried again by itself, with growing pauses. A new release reloads
// the executor of its installation, new settings only change the values of its methods. The list of installations and
// the methods of one are replaced as a whole, so a tool call reads them without a lock
internal sealed class PluginRuntime : IAsyncDisposable
{
    private const int MaxReasonLength = 500;

    // a load may start a process, so a client with many plugins does not start all of them at once
    private const int LoadsAtOnce = 4;

    private static readonly IReadOnlyDictionary<string, string> NoProblems = new Dictionary<string, string>();

    private readonly DaraApi _api;
    private readonly PluginFileStore _files;
    private readonly PluginExecutionMode _execution;
    private readonly Func<Guid, string, IPluginExecutor> _createExecutor;
    private readonly Action<DaraClientEvent> _raise;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly CoalescingWork _sync;
    private readonly RetryTimer _retry;
    // a reading of the manifest or a clear, never both
    private readonly SemaphoreSlim _work = new(1, 1);
    private readonly SemaphoreSlim _loads = new(LoadsAtOnce, LoadsAtOnce);
    // one download of a file at a time, two installations may have the same release
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _fileGates = new(StringComparer.Ordinal);

    // replaced as a whole under _work, in the order of the manifest
    private volatile IReadOnlyList<Installation> _installations = [];
    // the removed installations that still stop
    private volatile Task _retired = Task.CompletedTask;
    // the last reading of the manifest got through
    private volatile bool _isRead;
    // done when the next reading of the manifest starts, which is also how everything that failed is tried again
    private volatile TaskCompletionSource _nextSync = NewSignal();

    // createExecutor gives the executor of one installation (its id and the name of its plugin) in the mode execution
    public PluginRuntime(DaraApi api, PluginFileStore files, PluginExecutionMode execution, Func<Guid, string, IPluginExecutor> createExecutor,
        Action<DaraClientEvent> raise, TimeProvider timeProvider, ILogger<PluginRuntime> logger)
    {
        _api = api;
        _files = files;
        _execution = execution;
        _createExecutor = createExecutor;
        _raise = raise;
        _timeProvider = timeProvider;
        _logger = logger;
        _sync = new CoalescingWork(SyncAsync, OnSyncFailed, _stop.Token);
        _retry = new RetryTimer(_sync.Request, timeProvider);
    }

    public IReadOnlyList<InstallationView> Installations => _installations.Select(i => i.View).ToList();

    // null for a method the manifest does not give (unknown, disabled, removed) or a release that is not loaded
    public LoadedFunction? FindFunction(Guid installationId, string methodKey)
    {
        return Find(installationId)?.Functions.GetValueOrDefault(methodKey);
    }

    public void RequestSync()
    {
        _sync.Request();
    }

    // the console process of an installation ended too often: the installation shows Failed until a synchronization loads
    // it again
    public void MarkFailed(Guid installationId, string reason)
    {
        if (Find(installationId) is { } installation)
            installation.View = installation.View with { State = InstallationLoadState.Failed, Error = reason };
    }

    // waits until the manifest is read and no other reading is asked for
    public Task WhenManifestReadAsync(CancellationToken cancellationToken = default)
    {
        return _sync.WhenIdleAsync(cancellationToken);
    }

    // waits until this installation has what the manifest says now, whatever the others do; an installation the manifest
    // does not have needs no wait. Without the methods of its confirmed release it also waits while something that failed
    // is to be tried again: a manifest that could not be read, a file that could not be fetched or loaded
    public async Task WhenSettledAsync(Guid installationId, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var nextSync = _nextSync.Task;
            await _sync.WhenIdleAsync(cancellationToken);
            var installation = Find(installationId);
            if (installation != null)
                await installation.Work.WhenIdleAsync(cancellationToken);

            // a confirmation asks for the manifest again before the work ends
            if (!_sync.IsIdle || installation is { Work.IsIdle: false })
                continue;
            if (installation is { Functions.Count: > 0 } || _isRead && installation?.RetryCause is null)
                return;

            await nextSync.WaitAsync(cancellationToken);
        }
    }

    // waits until nothing is synchronized or asked for (a test, a clean stop)
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            await _sync.WhenIdleAsync(cancellationToken);
            foreach (var installation in _installations)
                await installation.Work.WhenIdleAsync(cancellationToken);
            await _retired.WaitAsync(cancellationToken);
            if (_sync.IsIdle && _installations.All(i => i.Work.IsIdle))
                return;
        }
    }

    // after a sign-out: nothing runs and nothing stays loaded, a download is cancelled; the files stay for the next
    // session. A synchronization asked for later waits
    public async Task ClearAsync()
    {
        await _work.WaitAsync();
        try
        {
            var installations = _installations;
            _installations = [];
            _isRead = false;
            _retry.Stop();
            await Task.WhenAll(installations.Select(RetireAsync));
            await _retired;
        }
        finally
        {
            _work.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _sync.WhenIdleAsync();
        await ClearAsync();
        await _retry.DisposeAsync();
        _stop.Dispose();
    }

    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private Installation? Find(Guid installationId)
    {
        return _installations.FirstOrDefault(i => i.Id == installationId);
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
            Interlocked.Exchange(ref _nextSync, NewSignal()).TrySetResult();
            await SyncManifestAsync(cancellationToken);
            _isRead = true;
            _retry.Stop();
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            _isRead = false;
            // without a session the next sign-in synchronizes anyway
            if (e is DaraApiException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
                _retry.Stop();
            else
                LogRetry("The plugins are", _retry.Start(e));
            throw;
        }
        finally
        {
            _work.Release();
        }
    }

    private void LogRetry(string what, TimeSpan pause)
    {
        _logger.LogInformation("{What} synchronized again in {Seconds} s", what, (int)pause.TotalSeconds);
    }

    private async Task SyncManifestAsync(CancellationToken cancellationToken)
    {
        var entries = (await _api.Installations.GetManifestAsync(cancellationToken)).Items;
        var before = _installations;
        var installations = entries
            .Select(entry => before.FirstOrDefault(i => i.Id == entry.PluginInstallationId) ?? CreateInstallation(entry))
            .ToList();
        var gone = before.Except(installations).ToList();

        RemoveUnusedFiles(entries, before);

        foreach (var (installation, entry) in installations.Zip(entries))
            installation.Entry = entry;
        _installations = installations;

        // a removed plugin stops by itself, its call ends first or, in a process of its own, gets a cancel; the others do not
        // wait for it
        if (gone.Count > 0)
            _retired = Task.WhenAll([_retired, .. gone.Select(RetireAsync)]);
        foreach (var installation in gone)
            _raise(new PluginRemoved(installation.Id, installation.View.PluginName));

        foreach (var installation in installations)
            installation.Work.Request();
    }

    // a file of a release that is downloaded or loaded right now must stay, so a busy client leaves them for the next time
    private void RemoveUnusedFiles(IReadOnlyList<ManifestEntryResponse> entries, IReadOnlyList<Installation> before)
    {
        if (!_retired.IsCompleted || before.Any(i => !i.Work.IsIdle))
            return;

        var assigned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            assigned.Add(entry.ReleaseHash);
            if (entry.InstalledReleaseHash is { } installedHash)
                assigned.Add(installedHash);
        }

        foreach (var removed in _files.RemoveAllExcept(assigned))
            _logger.LogInformation("Removed the plugin file {File}, no installation uses it", removed);
    }

    private Installation CreateInstallation(ManifestEntryResponse entry)
    {
        return new Installation(entry, _createExecutor(entry.PluginInstallationId, entry.PluginName),
            View(entry, InstallationLoadState.Installing, null, []), WorkAsync, OnSyncFailed,
            new RetryTimer(_sync.Request, _timeProvider), _stop.Token);
    }

    // one work of an installation: its entry of the manifest, then what the app sees of it
    private async Task WorkAsync(Installation installation, CancellationToken cancellationToken)
    {
        var entry = installation.Entry;
        installation.RetryCause = null;
        try
        {
            var old = installation.View;
            var (view, functions) = await SyncInstallationAsync(entry, installation, old.Error, cancellationToken);
            installation.Functions = functions;
            installation.View = view;

            if (view.State == InstallationLoadState.Loaded
                && (old.State != InstallationLoadState.Loaded || old.InstalledReleaseId != view.InstalledReleaseId
                    || !old.Functions.SequenceEqual(view.Functions)))
            {
                _raise(new PluginLoaded(view.InstallationId, view.PluginName, view.InstalledReleaseId!.Value, view.Functions, _execution));
            }
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            installation.RetryCause = e;
            throw;
        }
        finally
        {
            if (installation.RetryCause is { } cause && !cancellationToken.IsCancellationRequested)
                LogRetry($"{entry.PluginName} is", installation.Retry.Start(cause));
            else
                installation.Retry.Stop();
        }
    }

    // the target first (confirm or report), then the confirmed release with its methods. knownError is the error the app
    // heard of before, a retry does not raise it again
    private async Task<(InstallationView View, FrozenDictionary<string, LoadedFunction> Functions)> SyncInstallationAsync(
        ManifestEntryResponse entry, Installation installation, string? knownError, CancellationToken cancellationToken)
    {
        string? error = null;
        var state = InstallationLoadState.Installing;
        var names = new List<string>();
        var functions = new Dictionary<string, LoadedFunction>(StringComparer.Ordinal);

        if (entry.InstalledReleaseId != entry.ReleaseId)
        {
            if (installation.Failed is { } failed && failed.ReleaseId == entry.ReleaseId)
            {
                if (!failed.IsReported)
                    await ReportFailureAsync(entry, installation, failed, cancellationToken);
                error = $"the target release failed, a new release or a restart tries again: {failed.Error}";
            }
            else
            {
                var (confirmed, failure) = await InstallTargetAsync(entry, installation, knownError, cancellationToken);
                if (confirmed)
                {
                    // the next manifest gives the target as the confirmed release with its methods; a tool call waits for it
                    _sync.Request();
                    return (View(entry, InstallationLoadState.Installing, null, names), FrozenDictionary<string, LoadedFunction>.Empty);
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

                // it worked before, so the server hears it once, or the model would go on calling its methods
                if (!isTransient && installedId == entry.ReleaseId)
                {
                    if (installation.Failed?.ReleaseId != installedId)
                        installation.Failed = new FailedTarget(installedId, loadError);
                    if (!installation.Failed.IsReported)
                        await ReportFailureAsync(entry, installation, installation.Failed, cancellationToken);
                }
            }
            else
            {
                if (installedId == entry.ReleaseId)
                {
                    installation.Failed = null;
                    if (entry.HasFailed)
                        await ConfirmAsync(entry, installation, cancellationToken);
                }

                foreach (var method in entry.Methods.Where(m => !problems.ContainsKey(m.MethodKey)))
                {
                    names.Add(method.MethodKey);
                    functions[method.MethodKey] = new LoadedFunction(method.MethodKey, installation.Executor);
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

        return (View(entry, state, error, names), functions.ToFrozenDictionary(StringComparer.Ordinal));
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
                installation.Failed = new FailedTarget(entry.ReleaseId, error);
                await ReportFailureAsync(entry, installation, installation.Failed, cancellationToken);
            }

            return (false, error);
        }

        return (await ConfirmAsync(entry, installation, cancellationToken), null);
    }

    // false when the server did not take it
    private async Task<bool> ConfirmAsync(ManifestEntryResponse entry, Installation installation, CancellationToken cancellationToken)
    {
        try
        {
            await _api.Installations.ConfirmAsync(entry.PluginInstallationId, entry.ReleaseId, entry.ReleaseHash, cancellationToken);
            _logger.LogInformation("Confirmed release {ReleaseId} of {Plugin}", entry.ReleaseId, entry.PluginName);
            return true;
        }
        catch (DaraApiException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
        {
            // the installation changed meanwhile (another target, removed); its own signal brings the new state
            _logger.LogInformation("The server took no answer for {Plugin}: {Message}", entry.PluginName, e.Message);
            return false;
        }
        catch (Exception e) when (IsTransient(e, cancellationToken))
        {
            _logger.LogWarning("Release {ReleaseId} of {Plugin} could not be confirmed: {Message}", entry.ReleaseId, entry.PluginName, e.Message);
            installation.RetryCause = e;
            return false;
        }
    }

    // a report that did not get through goes again with the next synchronization, without loading the release again
    private async Task ReportFailureAsync(ManifestEntryResponse entry, Installation installation, FailedTarget failed,
        CancellationToken cancellationToken)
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
            installation.RetryCause = e;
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
                installation.RetryCause = e;
                return (NoProblems, $"the file of the release could not be fetched, trying again: {e.Message}", true);
            }

            if (fileError != null)
                return (NoProblems, fileError, false);
        }

        await _loads.WaitAsync(cancellationToken);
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
            installation.RetryCause = e;
            return (NoProblems, $"the release could not be loaded, trying again: {e.Message}", true);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return (NoProblems, $"the release could not be loaded: {e.Message}", false);
        }
        finally
        {
            _loads.Release();
        }
    }

    // null when the file of the release is here with its hash
    private async Task<string?> EnsureFileAsync(string hash, CancellationToken cancellationToken)
    {
        if (!PluginFileStore.IsValidHash(hash))
            return $"{hash} is not a sha-256";

        var gate = _fileGates.GetOrAdd(hash, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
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
        finally
        {
            gate.Release();
        }
    }

    private InstallationView View(ManifestEntryResponse entry, InstallationLoadState state, string? error, IReadOnlyList<string> functions)
    {
        return new InstallationView(entry.PluginInstallationId, entry.PluginName, entry.ReleaseId, entry.InstalledReleaseId, state, error,
            functions, _execution);
    }

    // stops the work of the installation, then its executor
    private async Task RetireAsync(Installation installation)
    {
        try
        {
            await installation.DisposeAsync();
        }
        catch (Exception e)
        {
            _logger.LogWarning("The executor of a plugin did not stop cleanly: {Message}", e.Message);
        }
    }

    // a target that cannot run, confirmed before or not, and whether the server knows it
    private sealed class FailedTarget(Guid releaseId, string error)
    {
        public Guid ReleaseId { get; } = releaseId;
        public string Error { get; } = error;
        public bool IsReported { get; set; }
    }

    // one installation: its entry of the manifest, its work, its executor with the release it has loaded and what the app
    // sees of it. Only its own work changes it, apart from Entry and MarkFailed
    private sealed class Installation : IAsyncDisposable
    {
        private readonly CancellationTokenSource _stop;
        private volatile ManifestEntryResponse _entry;
        private volatile InstallationView _view;
        private volatile FrozenDictionary<string, LoadedFunction> _functions = FrozenDictionary<string, LoadedFunction>.Empty;

        public Installation(ManifestEntryResponse entry, IPluginExecutor executor, InstallationView view,
            Func<Installation, CancellationToken, Task> work, Action<Exception> onError, RetryTimer retry, CancellationToken stop)
        {
            _entry = entry;
            _view = view;
            Id = entry.PluginInstallationId;
            Executor = executor;
            _stop = CancellationTokenSource.CreateLinkedTokenSource(stop);
            Work = new CoalescingWork(cancellationToken => work(this, cancellationToken), onError, _stop.Token);
            Retry = retry;
        }

        public Guid Id { get; }
        public IPluginExecutor Executor { get; }
        public CoalescingWork Work { get; }
        public RetryTimer Retry { get; }

        public ManifestEntryResponse Entry { get => _entry; set => _entry = value; }
        public InstallationView View { get => _view; set => _view = value; }
        public FrozenDictionary<string, LoadedFunction> Functions { get => _functions; set => _functions = value; }

        public string? LoadedHash { get; set; }
        public FailedTarget? Failed { get; set; }
        // what this work could not get through
        public Exception? RetryCause { get; set; }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await Work.WhenIdleAsync();
            await Retry.DisposeAsync();
            await Executor.DisposeAsync();
            _stop.Dispose();
        }
    }
}
