using System.Collections.Frozen;
using System.Reflection;
using Dara.Clients.Sdk.Plugins.Execution.Invocation;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Loading;
using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins.Execution.InProcess;

// the mode InProcess: the release runs in the process of the app, in a collectible context shared by the installations of
// the same release (by hash); every call gets a new instance of its class on the thread pool. A call that runs keeps its
// release in memory until it ends, an unload only starts when no installation uses the release any more
internal sealed class InProcessPluginExecutor : IPluginExecutor
{
    private readonly SharedContexts _contexts;
    private volatile Loaded? _loaded;

    public InProcessPluginExecutor(SharedContexts contexts)
    {
        _contexts = contexts;
    }

    public Task<IReadOnlyDictionary<string, string>> LoadAsync(PluginRelease release, CancellationToken cancellationToken)
    {
        var current = _loaded;
        var context = current?.Context.Hash == release.Hash ? current.Context : _contexts.Acquire(release.Hash, release.AssemblyPath);

        var methods = new Dictionary<string, Method>(StringComparer.Ordinal);
        var problems = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var function in release.Methods)
        {
            var resolved = FunctionResolver.Resolve(context.Assembly, function, out var problem);
            if (resolved is null)
                problems[function.MethodKey] = problem!;
            else
                methods[function.MethodKey] = new Method(resolved.Value.Type, resolved.Value.Method, ValuesOf(function.DefaultValues),
                    ValuesOf(function.FixedValues));
        }

        _loaded = new Loaded(context, methods.ToFrozenDictionary(StringComparer.Ordinal));
        if (current != null && current.Context != context)
            _contexts.Release(current.Context);

        return Task.FromResult<IReadOnlyDictionary<string, string>>(problems);
    }

    public async Task<FunctionOutcome> InvokeAsync(FunctionInvocation invocation, CancellationToken cancellationToken)
    {
        var loaded = _loaded;
        if (loaded is null || !loaded.Methods.TryGetValue(invocation.MethodKey, out var method))
            return new FunctionOutcome(false, null, $"{invocation.MethodKey} is not loaded on this client");

        return await Task.Run(() => FunctionInvoker.InvokeAsync(method.Type, method.Info, invocation.ArgumentsJson, method.DefaultValues,
            method.FixedValues, cancellationToken), CancellationToken.None);
    }

    public Task UnloadAsync()
    {
        var loaded = Interlocked.Exchange(ref _loaded, null);
        if (loaded != null)
            _contexts.Release(loaded.Context);

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await UnloadAsync();
    }

    private static IReadOnlyDictionary<string, string> ValuesOf(IReadOnlyList<ManifestValueResponse> values)
    {
        return values.ToDictionary(v => v.ParameterName, v => v.ValueJson, StringComparer.Ordinal);
    }

    private sealed record Loaded(PluginLoadContext Context, FrozenDictionary<string, Method> Methods);

    private sealed record Method(
        Type Type,
        MethodInfo Info,
        IReadOnlyDictionary<string, string> DefaultValues,
        IReadOnlyDictionary<string, string> FixedValues);

    // the contexts of the releases loaded in the process of the app, one per hash with the number of installations that
    // use it; one set per client
    internal sealed class SharedContexts
    {
        private readonly Lock _lock = new();
        private readonly Dictionary<string, (PluginLoadContext Context, int Users)> _contexts = new(StringComparer.Ordinal);

        // the file is read and checked against the hash only when no installation has the release loaded yet; a file
        // that cannot be loaded throws
        public PluginLoadContext Acquire(string hash, string assemblyPath)
        {
            lock (_lock)
            {
                if (_contexts.TryGetValue(hash, out var shared))
                {
                    _contexts[hash] = (shared.Context, shared.Users + 1);
                    return shared.Context;
                }

                var bytes = File.ReadAllBytes(assemblyPath);
                if (PluginFileStore.Hash(bytes) != hash)
                    throw new InvalidDataException("the file does not have the hash of the release");

                var context = PluginLoadContext.LoadRelease(hash, bytes);
                _contexts[hash] = (context, 1);
                return context;
            }
        }

        public void Release(PluginLoadContext context)
        {
            lock (_lock)
            {
                if (!_contexts.TryGetValue(context.Hash, out var shared) || shared.Context != context)
                    return;

                if (shared.Users > 1)
                {
                    _contexts[context.Hash] = (shared.Context, shared.Users - 1);
                    return;
                }

                _contexts.Remove(context.Hash);
                context.Unload();
            }
        }
    }
}
