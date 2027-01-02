using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Photino.Blazor;
using PhotinoX.App;

namespace Dara.Clients.Desktop.Window;

// the only file that knows the library of the window: one native window with the web view of the system and the
// components of the app in it
public static class DesktopWindow
{
    private const int Width = 1120, Height = 780;
    // narrower than 800 the styles of the panel turn the navigation into a menu, and that still works here
    private const int MinWidth = 480, MinHeight = 560;

    // shows the window until the user closes it, then disposes the services; gives the exit code of the program
    public static async Task<int> RunAsync<TRoot>(string dataFolder, Action<IServiceCollection> addServices, Action<ILoggingBuilder> useLogs)
        where TRoot : IComponent
    {
        // the files of the page are next to the program, whatever folder it was started from
        var builder = PhotinoBlazorApp.CreateBuilder(new PhotinoAppOptions { ContentRootPath = AppContext.BaseDirectory });
        addServices(builder.Services);
        useLogs(builder.Logging);
        builder.RootComponents.Add<TRoot>("#app");
        builder.ConfigureMainWindow(window =>
        {
            window
                .SetLogVerbosity(0)
                .SetTitle("Dara")
                .SetSize(Width, Height)
                .SetMinSize(MinWidth, MinHeight)
                .Center()
                .SetIconFile(Path.Combine(AppContext.BaseDirectory, "dara.ico"))
                .SetDevToolsEnabled(false)
                // the page needs no camera, microphone or place, and no key that reloads or prints it
                .SetGrantBrowserPermissions(false)
                .SetBrowserAcceleratorKeysEnabled(false);
            if (OperatingSystem.IsWindows())
                window.SetUserDataFolder(Path.Combine(dataFolder, "webview"));
        });

        await using var app = builder.Build();
        return app.Run();
    }
}
