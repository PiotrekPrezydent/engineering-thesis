using System.ComponentModel;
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

    // exit codes of shutdown
    private const int NothingScheduled = 1116;
    private const int AlreadyScheduled = 1190;

    public string OpenPresentation(
        Uri address,
        string roomName = DefaultRoomName,
        string allowedPresentationHosts = "",
        bool simulate = true)
    {
        if (!simulate)
        {
            new HostAllowList(allowedPresentationHosts).Check(address);
            Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true }, "the presentation could not be opened")?.Dispose();
        }

        return Report(roomName, simulate, $"opened {address}");
    }

    // the plugin has no interface to a projector, so the switch can only be simulated
    public string SwitchProjector(bool on, string roomName = DefaultRoomName, bool simulate = true)
    {
        if (!simulate)
            throw new InvalidOperationException("no projector is connected to this computer");

        return Report(roomName, simulate, $"projector {(on ? "on" : "off")}");
    }

    public string LockScreen(string roomName = DefaultRoomName, bool simulate = true)
    {
        if (!simulate)
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("locking the screen works only on Windows");

            Start(new ProcessStartInfo("rundll32.exe", "user32.dll,LockWorkStation"), "the screen could not be locked")?.Dispose();
        }

        return Report(roomName, simulate, "screen locked");
    }

    public string ScheduleShutdown(
        TimeOnly at,
        [StringLength(200)] string? message = null,
        string roomName = DefaultRoomName,
        bool allowShutdown = false,
        bool simulate = true)
    {
        CheckAllowed(allowShutdown);
        var now = DateTime.Now;
        var when = now.Date + at.ToTimeSpan();
        if (when <= now)
            when = when.AddDays(1);

        var seconds = (int)Math.Ceiling((when - now).TotalSeconds);
        if (!simulate)
            Schedule(seconds, message);

        var shown = string.IsNullOrWhiteSpace(message) ? "" : $" with the message \"{message}\"";
        return Report(roomName, simulate, $"shutdown at {at:HH:mm}, in {seconds / 60} min{shown}");
    }

    // takes back the shutdown of this computer that waits for its time, whoever scheduled it
    public string CancelShutdown(string roomName = DefaultRoomName, bool allowShutdown = false, bool simulate = true)
    {
        CheckAllowed(allowShutdown);
        if (!simulate)
            RunShutdown("/a");

        return Report(roomName, simulate, "shutdown cancelled");
    }

    private static void CheckAllowed(bool allowShutdown)
    {
        if (!allowShutdown)
            throw new InvalidOperationException("shutting this computer down is not allowed");
    }

    private static void Schedule(int seconds, string? message)
    {
        string[] time = ["/s", "/t", seconds.ToString(CultureInfo.InvariantCulture)];
        RunShutdown(string.IsNullOrWhiteSpace(message) ? time : [.. time, "/c", message]);
    }

    private static void RunShutdown(params string[] arguments)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("shutting down works only on Windows");

        using var process = Start(new ProcessStartInfo("shutdown", arguments) { UseShellExecute = false }, "shutdown did not start")
            ?? throw new InvalidOperationException("shutdown did not start");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(process.ExitCode switch
            {
                NothingScheduled => "no shutdown is scheduled",
                AlreadyScheduled => "a shutdown is already scheduled",
                _ => $"shutdown ended with code {process.ExitCode}",
            });
    }

    // the message of the system names the working folder of the process, so the model gets a short one
    private static Process? Start(ProcessStartInfo info, string failure)
    {
        try
        {
            return Process.Start(info);
        }
        catch (Win32Exception)
        {
            throw new InvalidOperationException(failure);
        }
    }

    private static string Report(string roomName, bool simulate, string action)
    {
        var line = $"{roomName}: {action}{(simulate ? " (simulated)" : "")}";
        Console.WriteLine(line);
        return line;
    }
}
