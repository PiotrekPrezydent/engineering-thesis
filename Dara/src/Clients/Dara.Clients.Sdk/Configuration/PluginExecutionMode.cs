namespace Dara.Clients.Sdk.Configuration;

public enum PluginExecutionMode
{
    // the plugin runs in an AssemblyLoadContext of the process of the app, its Console is the console of the app
    InProcess,

    // every installation runs in a process of its own with its own console window (a log file where there are no
    // windows); the app talks to it over a named pipe
    IsolatedConsole
}
