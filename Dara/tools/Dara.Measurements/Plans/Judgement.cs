namespace Dara.Measurements.Plans;

// two measures of one plan. Class: exactly a plan of the key. HasExpectedEffect: the plan changes and shows what a plan of
// the key does, with extra reads and arguments that the key names as harmless
public sealed record Judgement(string Class, bool HasExpectedEffect);
