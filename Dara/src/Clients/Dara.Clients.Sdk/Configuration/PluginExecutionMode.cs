namespace Dara.Clients.Sdk.Configuration;

public enum PluginExecutionMode
{
    // the plugin runs in an AssemblyLoadContext of the process of the app, its Console is the console of the app
    InProcess,

    // every installation runs in a process of its own without a window; the app talks to it over a named pipe and its
    // output goes to console.log of its work folder
    Isolated,

    // the same for a console app on Windows, with a console window of its own instead of the file
    IsolatedConsole
}
