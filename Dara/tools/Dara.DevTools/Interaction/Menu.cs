namespace Dara.DevTools.Interaction;

// a numbered menu shown until the user leaves it (0, or q in the main menu); the items are read again on every round,
// so lists that change (the processes) stay current. A failing action is printed, its message through redact, and
// the menu goes on
public sealed class Menu
{
    private readonly string _title;
    private readonly Prompt _prompt;
    private readonly Func<IReadOnlyList<MenuItem>> _items;
    private readonly bool _isMain;
    private readonly Func<string, string> _redact;

    public Menu(string title, Prompt prompt, Func<IReadOnlyList<MenuItem>> items, bool isMain = false, Func<string, string>? redact = null)
    {
        _title = title;
        _prompt = prompt;
        _items = items;
        _isMain = isMain;
        _redact = redact ?? (text => text);
    }

    public async Task RunAsync()
    {
        var leave = _isMain ? "q" : Prompt.Back;
        while (true)
        {
            var items = _items();
            _prompt.Say("");
            _prompt.Say(_title);
            for (var i = 0; i < items.Count; i++)
                _prompt.Say($"  {i + 1}. {items[i].Label} ({items[i].Command})");
            _prompt.Say(_isMain ? "  q. quit" : $"  {Prompt.Back}. back");

            var read = _prompt.ReadLine("Type a number or a command");
            if (read is null || read.Equals(leave, StringComparison.OrdinalIgnoreCase))
                return;

            if (read.Length == 0)
                continue;

            var item = Find(items, read);
            if (item is null)
            {
                _prompt.Say($"no command {read}");
                continue;
            }

            try
            {
                await item.Action();
            }
            catch (Exception e)
            {
                _prompt.Say(_redact($"{item.Command} failed: {e.GetType().Name}: {e.Message}"));
            }
        }
    }

    public static MenuItem? Find(IReadOnlyList<MenuItem> items, string read)
    {
        if (int.TryParse(read, out var number))
            return number >= 1 && number <= items.Count ? items[number - 1] : null;

        return items.FirstOrDefault(i => i.Command.Equals(read, StringComparison.OrdinalIgnoreCase));
    }
}
