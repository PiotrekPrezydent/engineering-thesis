using System.Runtime.InteropServices;

namespace Dara.Measurements.Series;

public sealed record MachineInfo(string System, string Processor, int LogicalProcessors, double MemoryGigabytes, string Runtime)
{
    public static MachineInfo Read()
    {
        return new MachineInfo(RuntimeInformation.OSDescription, Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "unknown",
            Environment.ProcessorCount, Math.Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024d / 1024 / 1024, 1),
            RuntimeInformation.FrameworkDescription);
    }
}
