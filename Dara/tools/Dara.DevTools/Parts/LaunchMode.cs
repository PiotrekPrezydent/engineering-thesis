namespace Dara.DevTools.Parts;

// where the output of a part goes
public enum LaunchMode
{
    // a hidden process with its output in Dara/.data/devtools/logs/<part>.log
    Background,
    // a console window of its own with the output in it
    Window
}
