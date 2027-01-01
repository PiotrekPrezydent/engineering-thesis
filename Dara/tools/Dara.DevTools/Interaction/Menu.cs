namespace Dara.DevTools.Interaction;

// a menu shown until the user leaves it; the items are read again on every round, so lists that change (the processes)
// stay current. A failing action is printed, its message through redact, and the menu goes on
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
        var selected = 0;
        while (true)
        {
            var items = _items();
            var list = new ChoiceList<MenuItem>(_title, items)
            {
                Hidden = items.SelectMany(i => i.Items).ToList(),
                IsMain = _isMain,
                Selected = selected
            };
            if (!_prompt.TryPick(list, out var item))
                return;

            // a typed command of a submenu leaves the row where it is
            selected = items.Contains(item) ? items.ToList().IndexOf(item) : selected;
            _prompt.Begin(item.Label);
            try
            {
                await (item.Items.Count > 0 ? new Menu(item.Label, _prompt, () => item.Items, redact: _redact).RunAsync() : item.Action());
            }
            catch (Exception e)
            {
                _prompt.Say(_redact($"x {item.Label}: {e.GetType().Name}: {e.Message}"));
            }
            finally
            {
                _prompt.End();
            }
        }
    }
}
