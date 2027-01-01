using System.Runtime.InteropServices;

namespace Dara.DevTools.Interaction.Screens;

// the colors and the second page of a terminal are escape sequences; a Windows console reads them only after a program
// has asked for it
internal static class EscapeSequences
{
    private const int StandardOutput = -11;
    private const uint VirtualTerminalProcessing = 0x4;

    // false when the console cannot read them
    public static bool TryEnable()
    {
        if (!OperatingSystem.IsWindows())
            return System.Environment.GetEnvironmentVariable("TERM") is not (null or "" or "dumb");

        var output = GetStdHandle(StandardOutput);
        return GetConsoleMode(output, out var mode) && SetConsoleMode(output, mode | VirtualTerminalProcessing);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr console, out uint mode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr console, uint mode);
}
