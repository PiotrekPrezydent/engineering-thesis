using System.Diagnostics;

namespace Dara.DevTools.Processes;

// something the tool runs in a window of its own (the server, a client); a restart prepares it again from scratch
public interface IDevTarget
{
    string Name { get; }

    // what to run, or null when it cannot start now (the target has said why)
    Task<ProcessStartInfo?> PrepareAsync();

    // runs once after the process ended, however it ended
    void CleanUp();
}
