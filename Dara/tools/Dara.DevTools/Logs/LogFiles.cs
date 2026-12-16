using Dara.DevTools.Environment;

namespace Dara.DevTools.Logs;

// Dara/.data/devtools/logs/<part>.log, written by the cmd of a part in the background (PartProcess); a new start moves
// the log of the last run to <part>.1.log
public static class LogFiles
{
    public static string PathOf(DevPaths paths, string part)
    {
        return Path.Combine(paths.LogsFolder, FileName(part) + ".log");
    }

    public static string PreviousOf(DevPaths paths, string part)
    {
        return Path.Combine(paths.LogsFolder, FileName(part) + ".1.log");
    }

    // the file for a new start
    public static string Prepare(DevPaths paths, string part)
    {
        Directory.CreateDirectory(paths.LogsFolder);
        var log = PathOf(paths, part);
        if (File.Exists(log))
        {
            try
            {
                File.Move(log, PreviousOf(paths, part), overwrite: true);
            }
            catch (IOException)
            {
                // still held by a process of the last run: the new run overwrites it
            }
        }

        return log;
    }

    private static string FileName(string part)
    {
        return new string(part.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '-').ToArray());
    }
}
