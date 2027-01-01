namespace Dara.DevTools.Interaction;

// one entry of a menu, at most five words with its state; with items of its own it opens a submenu
public sealed record MenuItem(string Command, string Label, Func<Task> Action) : Choice(Label, Command)
{
    public MenuItem(string command, string label, IReadOnlyList<MenuItem> items) : this(command, label, () => Task.CompletedTask)
    {
        Items = items;
    }

    public IReadOnlyList<MenuItem> Items { get; } = [];
}
