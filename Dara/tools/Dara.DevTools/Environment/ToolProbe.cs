using System.Diagnostics;
using System.Net.NetworkInformation;

namespace Dara.DevTools.Environment;

// the programs and ports of the computer: a .NET SDK that builds net10.0, docker, a port someone listens on
public static class ToolProbe
{
    public const int MinSdkMajor = 10;

    // an SDK 10 or newer (a newer one builds net10.0 too)
    public static bool HasSdk()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("dotnet", "--list-sdks") { RedirectStandardOutput = true, CreateNoWindow = true })!;
            var sdks = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return sdks.Split('\n').Any(l => int.TryParse(l.TrimStart().Split('.')[0], out var major) && major >= MinSdkMajor);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public static bool HasDocker()
    {
        return CanRun("docker", "--version");
    }

    public static bool CanRun(string fileName, string arguments)
    {
        try
        {
            var info = new ProcessStartInfo(fileName, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            using var process = Process.Start(info)!;
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public static bool IsPortInUse(int port)
    {
        return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == port);
    }
}
