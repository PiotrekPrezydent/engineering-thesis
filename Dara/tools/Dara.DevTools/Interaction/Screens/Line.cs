namespace Dara.DevTools.Interaction.Screens;

// one line of the screen, cut at the edge of the window
public sealed record Line(params Piece[] Pieces)
{
    public static readonly Line Empty = new();

    public static Line Of(string text, Tone tone = Tone.Plain)
    {
        return new Line(new Piece(text, tone));
    }
}
