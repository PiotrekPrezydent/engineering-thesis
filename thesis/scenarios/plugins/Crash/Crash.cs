namespace ScenarioPlugins;

public class Crash
{
    public string Exit(int code)
    {
        Environment.Exit(code);
        return "never";
    }

    public string Hello() => "hello";
}
