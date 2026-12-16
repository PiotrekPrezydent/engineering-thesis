namespace Dara.DevTools.Environment;

// a problem found before a start and how to fix it (a command of the tool where there is one); a blocking one stops the
// start, the others are printed
public sealed record Finding(bool Blocks, string Problem, string Fix);
