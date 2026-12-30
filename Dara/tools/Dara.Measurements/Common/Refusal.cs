namespace Dara.Measurements.Common;

// the program does not start or go on, and the message says why; the results on the disk stay as they were
public sealed class Refusal(string message) : Exception(message);
