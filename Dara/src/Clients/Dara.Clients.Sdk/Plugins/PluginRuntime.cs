using System.Collections.Frozen;
using System.Net;
using Dara.Clients.Sdk.Api;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Contracts.Plugins.Responses;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Plugins;

// the plugins of this client: a signal of the hub or a new connection starts a synchronization
// that reads the manifest over http, downloads a missing file by its hash, checks it, loads the target release and
// confirms it (or reports the failure) and loads the confirmed release whose functions run. The server says which
// release is confirmed, so a synchronization is safe to repeat: nothing is confirmed twice. One runs
// at a time; a signal during one asks for exactly one more. The map of methods is replaced as a whole, so a tool call
// reads it without a lock; a release nobody uses any more is unloaded and its file removed
internal sealed class PluginRuntime : IAsyncDisposable
{
    private const int MaxReasonLength = 500;

    private readonly DaraApi _api;
    private readonly PluginFileStore _files;
    private readonly Action<DaraClientEvent> _raise;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();

    // only the synchronization touches these
    private readonly Dictionary<string, PluginLoadContext> _contexts = new(StringComparer.Ordinal);
    private readonly HashSet<(Guid InstallationId, Guid ReleaseId)> _failedTargets = [];

    private volatile FrozenDictionary<(Guid InstallationId, string MethodKey), LoadedFunction> _functions =
        FrozenDictionary<(Guid InstallationId, string MethodKey), LoadedFunction>.Empty;
    private volatile IReadOnlyList<InstallationView> _installations = [];
    // 0 idle, 1 running, 2 running and one more asked for
    private int _state;
    private Task _running = Task.CompletedTask;

    public PluginRuntime(DaraApi api, PluginFileStore files, Action<DaraClientEvent> raise, ILogger<PluginRuntime> logger)
    {
        _api = api;
        _files = files;
        _raise = raise;
        _logger = logger;
    }

    public IReadOnlyList<InstallationView> Installations => _installations;

    // null for a method the manifest does not give (unknown, disabled, removed) or a release that is not loaded
    public LoadedFunction? FindFunction(Guid installationId, string methodKey)
    {
        return _functions.GetValueOrDefault((installationId, methodKey));
    }

    public void RequestSync()
    {
        while (true)
        {
            var state = Volatile.Read(ref _state);
            if (state == 2)
                return;

            if (Interlocked.CompareExchange(ref _state, state + 1, state) != state)
                continue;

            if (state == 0)
                _running = Task.Run(RunAsync, CancellationToken.None);
            return;
        }
    }

    // waits until no synchronization runs or is asked for (tests, a clean stop)
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        while (Volatile.Read(ref _state) != 0)
        {
            await Task.Yield();
            await _running.WaitAsync(cancellationToken);
        }
    }

    // after a sign-out: nothing runs and nothing stays loaded; the files stay for the next session
    public async Task ClearAsync()
    {
        await WhenIdleAsync();
        _functions = FrozenDictionary<(Guid InstallationId, string MethodKey), LoadedFunction>.Empty;
        _installations = [];
        foreach (var context in _contexts.Values)
            context.Unload();
        _contexts.Clear();
        _failedTargets.Clear();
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
        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        do
        {
            try
            {
                await SyncAsync(_stop.Token);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                Volatile.Write(ref _state, 0);
                return;
            }
            catch (Exception e) when (e is HttpRequestException or DaraApiException or IOException or TaskCanceledException)
            {
                _logger.LogWarning("The plugins could not be synchronized: {Message}", e.Message);
                _raise(new PluginSyncFailed(e.Message));
            }
            catch (Exception e)
            {
                _logger.LogError(e, "The synchronization of the plugins failed");
                _raise(new PluginSyncFailed(e.Message));
            }
        }
        // 1 to 0 ends, 2 to 1 runs once more
        while (Interlocked.Decrement(ref _state) > 0);
    }

    private async Task SyncAsync(CancellationToken cancellationToken)
    {
        var plugins = (await _api.Installations.GetManifestAsync(cancellationToken)).Items;
        var before = _installations.ToDictionary(i => i.InstallationId);
        var functions = new Dictionary<(Guid InstallationId, string MethodKey), LoadedFunction>();
        var views = new List<InstallationView>();
        var assigned = new HashSet<string>(StringComparer.Ordinal);

        foreach (var plugin in plugins)
        {
            assigned.Add(plugin.ReleaseHash);
            if (plugin.InstalledReleaseHash is { } installedHash)
                assigned.Add(installedHash);

            views.Add(await SyncInstallationAsync(plugin, functions, cancellationToken));
        }

        _functions = functions.ToFrozenDictionary();
        _installations = views;

        foreach (var hash in _contexts.Keys.Where(h => !assigned.Contains(h)).ToList())
        {
            // a running call keeps its release in memory until it ends, the unload only starts here
            _contexts.Remove(hash, out var context);
            context!.Unload();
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
                _raise(new PluginLoaded(view.InstallationId, view.PluginName, view.InstalledReleaseId!.Value, view.Functions,
                    PluginExecutionMode.InProcess));
            }
        }

        foreach (var gone in before.Values.Where(old => views.All(v => v.InstallationId != old.InstallationId)))
            _raise(new PluginRemoved(gone.InstallationId, gone.PluginName));
    }

    // the target first (confirm or report), then the confirmed release with its functions; a failure of one
    // installation does not stop the others
    private async Task<InstallationView> SyncInstallationAsync(ManifestEntryResponse plugin,
        Dictionary<(Guid InstallationId, string MethodKey), LoadedFunction> functions,
        CancellationToken cancellationToken)
    {
        string? error = null;
        var state = InstallationLoadState.Installing;
        var names = new List<string>();

        if (plugin.InstalledReleaseId != plugin.ReleaseId && !_failedTargets.Contains((plugin.PluginInstallationId, plugin.ReleaseId)))
            error = await InstallTargetAsync(plugin, cancellationToken);
        else if (plugin.InstalledReleaseId != plugin.ReleaseId)
            error = "the target release failed, a new release or a restart tries again";

        if (error != null)
            state = InstallationLoadState.Failed;

        if (plugin.InstalledReleaseId is { } installedId && plugin.InstalledReleaseHash is { } installedHash)
        {
            var (context, loadError) = await LoadReleaseAsync(installedHash, cancellationToken);
            if (context is null)
            {
                error = loadError;
                state = InstallationLoadState.Failed;
                _raise(new PluginFailed(plugin.PluginInstallationId, plugin.PluginName, installedId, loadError!));
            }
            else
            {
                var problems = new List<string>();
                foreach (var function in plugin.Methods)
                {
                    var resolved = FunctionResolver.Resolve(context.Assembly, function, out var problem);
                    if (resolved is null)
                    {
                        problems.Add(problem!);
                        continue;
                    }

                    names.Add(function.MethodKey);
                    functions[(plugin.PluginInstallationId, function.MethodKey)] = new LoadedFunction(plugin.PluginInstallationId, plugin.PluginName,
                        function.MethodKey, resolved.Value.Type, resolved.Value.Method,
                        function.DefaultValues.ToDictionary(v => v.ParameterName, v => v.ValueJson, StringComparer.Ordinal),
                        function.FixedValues.ToDictionary(v => v.ParameterName, v => v.ValueJson, StringComparer.Ordinal));
                }

                if (problems.Count > 0)
                {
                    error = string.Join("; ", problems);
                    _raise(new PluginFailed(plugin.PluginInstallationId, plugin.PluginName, installedId, error));
                }

                // the confirmed release runs while a target waits; a failed target leaves the installation Failed with the
                // functions of the confirmed release still running
                if (plugin.InstalledReleaseId == plugin.ReleaseId || state != InstallationLoadState.Failed)
                    state = problems.Count == 0 ? InstallationLoadState.Loaded : InstallationLoadState.Failed;
            }
        }

        return new InstallationView(plugin.PluginInstallationId, plugin.PluginName, plugin.ReleaseId, plugin.InstalledReleaseId, state, error,
            names);
    }

    // returns the reason of a failure, null when the target is confirmed
    private async Task<string?> InstallTargetAsync(ManifestEntryResponse plugin, CancellationToken cancellationToken)
    {
        var (context, error) = await LoadReleaseAsync(plugin.ReleaseHash, cancellationToken);
        try
        {
            if (context is null)
            {
                _failedTargets.Add((plugin.PluginInstallationId, plugin.ReleaseId));
                _raise(new PluginFailed(plugin.PluginInstallationId, plugin.PluginName, plugin.ReleaseId, error!));
                await _api.Installations.ReportFailureAsync(plugin.PluginInstallationId, plugin.ReleaseId,
                    error!.Length > MaxReasonLength ? error[..MaxReasonLength] : error, cancellationToken);
                return error;
            }

            await _api.Installations.ConfirmAsync(plugin.PluginInstallationId, plugin.ReleaseId, plugin.ReleaseHash, cancellationToken);
            _logger.LogInformation("Confirmed release {ReleaseId} of {Plugin}", plugin.ReleaseId, plugin.PluginName);
            return null;
        }
        catch (DaraApiException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
        {
            // the installation changed meanwhile (another target, removed); its own signal brings the new state
            _logger.LogInformation("The server took no answer for {Plugin}: {Message}", plugin.PluginName, e.Message);
            return null;
        }
    }

    // the loaded context of a release, or the reason why there is none: the local file when its hash matches, otherwise
    // a download checked against the hash
    private async Task<(PluginLoadContext? Context, string? Error)> LoadReleaseAsync(string hash, CancellationToken cancellationToken)
    {
        if (_contexts.TryGetValue(hash, out var loaded))
            return (loaded, null);

        if (!PluginFileStore.IsValidHash(hash))
            return (null, $"{hash} is not a sha-256");

        var bytes = await _files.ReadVerifiedAsync(hash, cancellationToken);
        if (bytes is null)
        {
            bytes = await _api.Plugins.DownloadFileAsync(hash, cancellationToken);
            if (bytes is null)
                return (null, "the server has no file for this release");

            if (PluginFileStore.Hash(bytes) != hash)
                return (null, "the downloaded file does not have the hash of the release");

            await _files.SaveAsync(hash, bytes, cancellationToken);
        }

        try
        {
            var context = PluginLoadContext.LoadRelease(hash, bytes);
            _contexts[hash] = context;
            return (context, null);
        }
        catch (Exception e) when (e is BadImageFormatException or FileLoadException or System.Reflection.ReflectionTypeLoadException)
        {
            return (null, $"the release could not be loaded: {e.Message}");
        }
    }
}
