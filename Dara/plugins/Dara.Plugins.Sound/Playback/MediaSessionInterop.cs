using System.Runtime.InteropServices;

namespace Dara.Plugins.Sound.Playback;

// the interfaces of Windows.Media.Control as the system declares them. Each begins with the three methods of IInspectable,
// a method without a signature only keeps the order, and the ones after the last used are left out
internal enum PlaybackStatus
{
    Closed,
    Opened,
    Changing,
    Stopped,
    Playing,
    Paused,
}

[ComImport, Guid("2050c4ee-11a0-57de-aed7-c97c70338245"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMediaSessionManagerStatics
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    IAsyncMediaSessionManager RequestAsync();
}

[ComImport, Guid("cace8eac-e86e-504a-ab31-5ff8ff1bce49"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMediaSessionManager
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    IMediaSession? GetCurrentSession();

    IMediaSessionList GetSessions();
}

[ComImport, Guid("7148c835-9b14-5ae2-ab85-dc9b1c14e1a8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMediaSession
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    void GetSourceAppUserModelId();

    void TryGetMediaPropertiesAsync();

    void GetTimelineProperties();

    IMediaPlaybackInfo GetPlaybackInfo();

    IAsyncBoolean TryPlayAsync();

    IAsyncBoolean TryPauseAsync();

    void TryStopAsync();

    void TryRecordAsync();

    void TryFastForwardAsync();

    void TryRewindAsync();

    IAsyncBoolean TrySkipNextAsync();

    IAsyncBoolean TrySkipPreviousAsync();
}

[ComImport, Guid("94b4b6cf-e8ba-51ad-87a7-c10ade106127"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMediaPlaybackInfo
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    void GetControls();

    PlaybackStatus GetPlaybackStatus();
}

// IVectorView<GlobalSystemMediaTransportControlsSession>
[ComImport, Guid("9b2672da-5088-5a1d-acd9-a3fc5ef1cfa4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMediaSessionList
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    IMediaSession GetAt(uint index);

    uint GetSize();
}

[ComImport, Guid("00000036-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAsyncInfo
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    uint GetId();

    int GetStatus();
}

// IAsyncOperation<GlobalSystemMediaTransportControlsSessionManager>
[ComImport, Guid("3eec115e-7346-5c27-8c5f-da78514a277b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAsyncMediaSessionManager
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    void SetCompleted();

    void GetCompleted();

    IMediaSessionManager GetResults();
}

// IAsyncOperation<bool>
[ComImport, Guid("cdb5efb3-5788-509d-9be1-71ccb8a3362a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAsyncBoolean
{
    void GetIids();

    void GetRuntimeClassName();

    void GetTrustLevel();

    void SetCompleted();

    void GetCompleted();

    [return: MarshalAs(UnmanagedType.U1)]
    bool GetResults();
}
