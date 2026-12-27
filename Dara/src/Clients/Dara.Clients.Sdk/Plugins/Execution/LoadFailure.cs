namespace Dara.Clients.Sdk.Plugins.Execution;

// why a release did not load: this computer (too slow, a locked file, a process that ended) or the release itself. Only
// the second one makes the release broken
internal static class LoadFailure
{
    public static bool IsTransient(Exception e)
    {
        // the runtime reports a broken or missing assembly with these two, which are io errors by their type
        if (e is FileLoadException or FileNotFoundException)
            return false;

        return e is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException;
    }
}
