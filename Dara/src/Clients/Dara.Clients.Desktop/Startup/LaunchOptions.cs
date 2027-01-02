using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Desktop.Startup;

// the arguments of the command line, as --key value or --key=value: --instance is the folder of the device,
// %LOCALAPPDATA%/Dara/<name>, so two devices run on one computer, --server the address the first screen proposes.
// A window has no console to complain to, so a wrong argument is a sentence the window shows instead of the device
public sealed record LaunchOptions(string Instance, string? Server = null, string? Problem = null)
{
    public const string DefaultInstance = "desktop";
    private const string InstanceKey = "--instance";
    private const string ServerKey = "--server";

    public string DataFolder => DaraClientOptions.InstanceFolder(Instance);

    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        var options = new LaunchOptions(DefaultInstance);
        for (var i = 0; i < args.Count; i++)
        {
            var parts = args[i].Split('=', 2);
            if (parts[0] is not (InstanceKey or ServerKey))
                return Wrong($"{args[i]} is not an argument of this program. It knows {InstanceKey} <name> and {ServerKey} <address>.");

            var value = parts.Length == 2 ? parts[1] : i + 1 < args.Count ? args[++i] : "";
            if (value.Length == 0)
                return Wrong($"{parts[0]} needs a value.");

            if (parts[0] == ServerKey)
                options = options with { Server = value };
            else if (DaraClientOptions.IsValidInstanceName(value))
                options = options with { Instance = value };
            else
                return Wrong($"{InstanceKey} takes 1 to 64 letters, digits, - or _.");
        }

        return options;
    }

    private static LaunchOptions Wrong(string problem) => new(DefaultInstance, Problem: problem);
}
