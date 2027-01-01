namespace Dara.DevTools.Interaction;

// the rows of a menu or of a question and the row that leaves it. Hidden rows are not shown, but their command works: the
// main menu knows the commands of its submenus
public sealed record ChoiceList<T>(string Title, IReadOnlyList<T> Choices) where T : Choice
{
    public IReadOnlyList<T> Hidden { get; init; } = [];
    public bool IsMain { get; init; }
    public bool IsQuestion { get; init; }

    // the row to begin at
    public int Selected { get; init; }

    public string LeaveKey => IsMain ? "q" : Prompt.Back;
    public string LeaveLabel => IsMain ? "Quit" : "Back";

    public bool Leaves(string read)
    {
        return read.Equals(LeaveKey, StringComparison.OrdinalIgnoreCase);
    }

    // by its number or its command
    public T? Find(string read)
    {
        if (int.TryParse(read, out var number))
            return number >= 1 && number <= Choices.Count ? Choices[number - 1] : null;

        return Choices.Concat(Hidden).FirstOrDefault(c => read.Equals(c.Command, StringComparison.OrdinalIgnoreCase));
    }
}
