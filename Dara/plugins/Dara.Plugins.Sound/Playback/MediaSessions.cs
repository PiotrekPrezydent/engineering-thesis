using System.Runtime.InteropServices;

namespace Dara.Plugins.Sound.Playback;

// the players that report to Windows what they play (music apps, browsers and others), the same that the media keys
// control. A media key only switches between playing and a pause, so "pause" could start the music; a session tells its
// state, and a change counts only when the player reports it
internal static class MediaSessions
{
    private const string ManagerClass = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";
    private const int Started = 0;
    private const int Completed = 1;

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    // false when it already plays
    public static async Task<bool> PlayAsync(CancellationToken cancellationToken)
    {
        var session = await CurrentAsync(cancellationToken);
        if (IsPlaying(session))
            return false;

        await AskAsync(session.TryPlayAsync(), cancellationToken);
        await WaitUntilAsync(() => IsPlaying(session), cancellationToken);
        return true;
    }

    // pauses every player that plays, false when none does
    public static async Task<bool> PauseAllAsync(CancellationToken cancellationToken)
    {
        var sessions = (await ManagerAsync(cancellationToken)).GetSessions();
        var playing = Enumerable.Range(0, (int)sessions.GetSize())
            .Select(index => sessions.GetAt((uint)index))
            .Where(IsPlaying)
            .ToList();
        foreach (var session in playing)
        {
            await AskAsync(session.TryPauseAsync(), cancellationToken);
            await WaitUntilAsync(() => !IsPlaying(session), cancellationToken);
        }

        return playing.Count > 0;
    }

    public static async Task NextAsync(CancellationToken cancellationToken)
    {
        await AskAsync((await CurrentAsync(cancellationToken)).TrySkipNextAsync(), cancellationToken);
    }

    public static async Task PreviousAsync(CancellationToken cancellationToken)
    {
        await AskAsync((await CurrentAsync(cancellationToken)).TrySkipPreviousAsync(), cancellationToken);
    }

    private static async Task<IMediaSession> CurrentAsync(CancellationToken cancellationToken)
    {
        return (await ManagerAsync(cancellationToken)).GetCurrentSession()
            ?? throw new InvalidOperationException("no player is open on this device");
    }

    private static async Task<IMediaSessionManager> ManagerAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("players are controlled only on Windows");

        Marshal.ThrowExceptionForHR(WindowsCreateString(ManagerClass, ManagerClass.Length, out var name));
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(name, typeof(IMediaSessionManagerStatics).GUID, out var factory));
            var request = factory.RequestAsync();
            await EndAsync(request, cancellationToken);
            return request.GetResults();
        }
        finally
        {
            _ = WindowsDeleteString(name);
        }
    }

    private static bool IsPlaying(IMediaSession session)
    {
        return session.GetPlaybackInfo().GetPlaybackStatus() == PlaybackStatus.Playing;
    }

    private static async Task AskAsync(IAsyncBoolean command, CancellationToken cancellationToken)
    {
        await EndAsync(command, cancellationToken);
        if (!command.GetResults())
            throw new InvalidOperationException("the player does not take this command now");
    }

    private static async Task EndAsync(object operation, CancellationToken cancellationToken)
    {
        var info = (IAsyncInfo)operation;
        await WaitUntilAsync(() => info.GetStatus() != Started, cancellationToken);
        if (info.GetStatus() != Completed)
            throw new InvalidOperationException("the player did not answer");
    }

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        var end = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 > end)
                throw new TimeoutException("the player did not react");

            await Task.Delay(Poll, cancellationToken);
        }
    }

    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string text, int length, out IntPtr result);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(IntPtr text);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(IntPtr className, in Guid interfaceId, out IMediaSessionManagerStatics factory);
}
