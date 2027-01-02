using Dara.Clients.Desktop.Device;
using Dara.Clients.Desktop.Startup;
using Dara.Clients.Desktop.Views;
using Dara.Clients.Desktop.Window;
using Dara.Clients.Sdk.Plugins.Execution.Isolated;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Desktop;

// the window of one device and the host of its plugins; the same executable is also the process of one plugin
// installation in the isolated console mode. LaunchOptions describes the arguments
public static class Program
{
    // no await before the window runs: macOS and Linux want it on the main thread of the process
    public static async Task<int> Main(string[] args)
    {
        if (DaraPluginProcess.TryRun(args) is { } exitCode)
            return exitCode;

        var launch = LaunchOptions.Parse(args);
        return await DesktopWindow.RunAsync<App>(launch.DataFolder, services => services
                .AddSingleton(launch)
                .AddSingleton(TimeProvider.System)
                .AddSingleton<DeviceSession>(),
            UseLogs);
    }

    // stderr, so a window started from a terminal or a script tells there what happens; a double click shows none
    private static void UseLogs(ILoggingBuilder logging)
    {
        logging
            .ClearProviders()
            .SetMinimumLevel(LogLevel.Warning)
            .AddFilter(typeof(App).FullName, LogLevel.Information)
            .AddSimpleConsole(console =>
            {
                console.SingleLine = true;
                console.TimestampFormat = "HH:mm:ss ";
            })
            .AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
    }
}
