namespace Dara.DevTools.Parts;

// where the output of a part goes
public enum LaunchMode
{
    // a hidden process with its output in Dara/.data/devtools/logs/<part>.log
    Background,
    // a console window of its own with the output in it
    Window
}

// what a part runs: the program, its arguments and folder, and the variables of its own process (dotnet watch,
// Urls), which never go to the process of the tool
public sealed record PartLaunch(string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory, LaunchMode Mode)
{
    // a part that is up without a process of its own (the panel already built)
    public static PartLaunch None { get; } = new("", [], "", LaunchMode.Background);

    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    public bool IsNone => ReferenceEquals(this, None);
}
