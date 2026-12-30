using System.Diagnostics;

namespace Dara.DevTools.Clients;

// the instance of a console client of the tool: its name dt-<name> and its folder %LOCALAPPDATA%/Dara/<instance>
// (state.json, plugins/), removed after the client ends
public static class ClientInstance
{
    public const string Prefix = "dt-";
    public const int MaxLength = 64;
    public const int RemoveAttempts = 10;

    private static readonly TimeSpan RemovePause = TimeSpan.FromMilliseconds(500);

    // dt- and the letters, digits, - and _ of the name, at most 64 characters (DaraClientOptions.IsValidInstanceName)
    public static string InstanceName(string name)
    {
        var plain = new string(name.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray());
        if (plain.Length == 0)
            plain = "client";

        return Prefix + plain[..Math.Min(plain.Length, MaxLength - Prefix.Length)];
    }

    public static string DataFolder(string instance)
    {
        return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Dara", instance);
    }

    // the files of the instance may stay locked for a moment after the exit (the plugin processes of the client end
    // within 5 s), so it tries 10 times every half second
    public static (bool Removed, int Attempts, TimeSpan Took) RemoveFolder(string instance)
    {
        var folder = DataFolder(instance);
        var watch = Stopwatch.StartNew();
        var attempts = 0;
        while (Directory.Exists(folder))
        {
            attempts++;
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempts >= RemoveAttempts)
                    return (false, attempts, watch.Elapsed);

                Thread.Sleep(RemovePause);
            }
        }

        return (true, attempts, watch.Elapsed);
    }
}
