using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Dara.Plugins.Sound.Volume;

// the default output of Windows through its Core Audio interfaces
[SupportedOSPlatform("windows")]
internal static class WindowsVolume
{
    private const int NotFound = unchecked((int)0x80070490);
    private const int OutputFlow = 0;
    private const int MultimediaRole = 1;
    private const int AnyContext = 23;

    private static readonly Guid DeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    public static VolumeState Read()
    {
        return Use(endpoint => new VolumeState((int)Math.Round(endpoint.GetMasterVolumeLevelScalar() * 100), endpoint.GetMute()));
    }

    public static void SetPercent(int percent)
    {
        Use(endpoint =>
        {
            endpoint.SetMasterVolumeLevelScalar(percent / 100f, Guid.Empty);
            return true;
        });
    }

    public static void SetMuted(bool muted)
    {
        Use(endpoint =>
        {
            endpoint.SetMute(muted, Guid.Empty);
            return true;
        });
    }

    // the message of the system is in its own language, so the model gets a short one
    private static T Use<T>(Func<IAudioEndpointVolume, T> action)
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(DeviceEnumerator)!)!;
            var device = enumerator.GetDefaultAudioEndpoint(OutputFlow, MultimediaRole);
            return action((IAudioEndpointVolume)device.Activate(typeof(IAudioEndpointVolume).GUID, AnyContext, IntPtr.Zero));
        }
        catch (COMException e)
        {
            throw new InvalidOperationException(e.HResult == NotFound
                ? "this device has no sound output"
                : "the sound of this device cannot be controlled now");
        }
    }

    // only the methods used here have a signature, the others keep the order of the interface
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints();

        IMMDevice GetDefaultAudioEndpoint(int flow, int role);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object Activate(in Guid interfaceId, int context, IntPtr parameters);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify();

        void UnregisterControlChangeNotify();

        void GetChannelCount();

        void SetMasterVolumeLevel();

        void SetMasterVolumeLevelScalar(float level, in Guid eventContext);

        void GetMasterVolumeLevel();

        float GetMasterVolumeLevelScalar();

        void SetChannelVolumeLevel();

        void SetChannelVolumeLevelScalar();

        void GetChannelVolumeLevel();

        void GetChannelVolumeLevelScalar();

        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, in Guid eventContext);

        [return: MarshalAs(UnmanagedType.Bool)]
        bool GetMute();
    }
}
