namespace ScenarioPlugins;

public class Lamp
{
    public string Toggle(bool on) => on ? "lamp on (release 1)" : "lamp off (release 1)";

    // writes to the file when it starts and when it ends, so a scenario sees how many times it ran
    public string Slow(int seconds, string file)
    {
        File.AppendAllText(file, "start\n");
        Thread.Sleep(seconds * 1000);
        File.AppendAllText(file, "end\n");
        return "slow done";
    }

    public string Broken() => throw new InvalidOperationException("the lamp has no power");
}
