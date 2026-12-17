namespace Dara.DevTools.Interaction;

// one entry of a menu: typed as its number or as its command
public sealed record MenuItem(string Command, string Label, Func<Task> Action);
