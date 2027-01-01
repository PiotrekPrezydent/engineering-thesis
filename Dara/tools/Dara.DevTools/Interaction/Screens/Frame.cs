namespace Dara.DevTools.Interaction.Screens;

// one picture of the screen. The top and the body are made again for every drawing, so the state of the parts in them is
// current; in a low window the body gives way, around its line in the tone Selected
public sealed record Frame(Func<IReadOnlyList<Line>> Top, Func<IReadOnlyList<Line>> Body, IReadOnlyList<Line> Bottom);
