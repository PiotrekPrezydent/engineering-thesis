using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Globalization;
using Dara.Plugins.RoomComputer.Guards;

namespace Dara.Plugins.RoomComputer.Functions;

// sample plugin: the computer of a lecture room with its projector. By default it only reports each action; with
// simulate off it acts on the computer, within the hidden parameters fixed by the installation
public class RoomComputer
{
    private const string DefaultRoomName = "room 101";

    public string OpenPresentation(
        Uri address,
        [Range(1, 500)] int slide = 1,
        string roomName = DefaultRoomName,
        string allowedPresentationHosts = "",
        bool simulate = true)
    {
        if (!simulate)
        {
            new HostAllowList(allowedPresentationHosts).Check(address);
            Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }

        return Report(roomName, simulate, $"opened {address} at slide {slide}");
    }

    // the plugin has no interface to a projector yet, so the switch is only reported
    public bool SwitchProjector(bool on, string roomName = DefaultRoomName, bool simulate = true)
    {
        Report(roomName, simulate, $"projector {(on ? "on" : "off")}");
        return on;
    }

    public void LockScreen(string roomName = DefaultRoomName, bool simulate = true)
    {
        if (!simulate)
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("locking the screen works only on Windows");

            Process.Start("rundll32.exe", "user32.dll,LockWorkStation")?.Dispose();
        }

        Report(roomName, simulate, "screen locked");
    }

    public string ScheduleShutdown(
        TimeOnly at,
        [StringLength(200)] string? message = null,
        string roomName = DefaultRoomName,
        bool allowShutdown = false,
        bool simulate = true)
    {
        if (!allowShutdown)
            throw new InvalidOperationException("shutting this computer down is not allowed");

        var now = DateTime.Now;
        var when = now.Date + at.ToTimeSpan();
        if (when <= now)
            when = when.AddDays(1);

        var seconds = (int)Math.Ceiling((when - now).TotalSeconds);
        if (!simulate)
            StartShutdown(seconds, message);

        var shown = string.IsNullOrWhiteSpace(message) ? "" : $" with the message \"{message}\"";
        return Report(roomName, simulate, $"shutdown at {at:HH:mm}, in {seconds / 60} min{shown}");
    }

    private static void StartShutdown(int seconds, string? message)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("shutting down works only on Windows");

        var info = new ProcessStartInfo("shutdown") { UseShellExecute = false };
        info.ArgumentList.Add("/s");
        info.ArgumentList.Add("/t");
        info.ArgumentList.Add(seconds.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(message))
        {
            info.ArgumentList.Add("/c");
            info.ArgumentList.Add(message);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("shutdown did not start");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"shutdown ended with code {process.ExitCode}");
    }

    private static string Report(string roomName, bool simulate, string action)
    {
        var line = $"{roomName}: {action}{(simulate ? " (simulated)" : "")}";
        Console.WriteLine(line);
        return line;
    }
}
