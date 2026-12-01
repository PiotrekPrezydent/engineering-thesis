using System.Diagnostics;
using System.Globalization;

namespace Clients.Plugins.RoomComputer;

// a sample plugin only shows its call: a new console window with the function name and the arguments
internal static class ConsoleWindow
{
    public static void Show(string function, params (string Name, object? Value)[] arguments)
    {
        var lines = new List<string> { function };
        lines.AddRange(arguments.Select(a => $"  {a.Name} = {Convert.ToString(a.Value, CultureInfo.InvariantCulture) ?? "null"}"));

        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine(string.Join(Environment.NewLine, lines));
            return;
        }

        // a file keeps the text away from the parsing of cmd, the window deletes it after showing it
        var file = Path.Combine(Path.GetTempPath(), $"dara-call-{Guid.NewGuid():N}.txt");
        File.WriteAllLines(file, lines);
        Process.Start(new ProcessStartInfo("cmd.exe", $"/k title {function} & type \"{file}\" & del \"{file}\"")
        {
            UseShellExecute = true
        });
    }
}
