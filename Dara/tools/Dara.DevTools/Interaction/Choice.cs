namespace Dara.DevTools.Interaction;

// one row of a list: a short label, the command it can be typed as and the state shown next to it, read for
// every drawing; a row that starts a group has a gap before it
public record Choice(string Label, string? Command = null)
{
    public Func<PartState>? State { get; init; }
    public bool StartsGroup { get; init; }
}
