using Dara.DevTools.Interaction.Screens;

namespace Dara.DevTools.Interaction;

// the state of a part in one word and its color
public sealed record PartState(string Word, Tone Tone)
{
    public static readonly PartState Running = new("running", Tone.Good);
    public static readonly PartState Starting = new("starting", Tone.Warning);
    public static readonly PartState Done = new("done", Tone.Good);
    public static readonly PartState Failed = new("failed", Tone.Bad);
    public static readonly PartState Stopped = new("stopped", Tone.Dim);

    // a shape of its own, so the colors are not the only sign
    public string Mark => this == Stopped ? "○" : this == Failed ? "×" : "●";
}
