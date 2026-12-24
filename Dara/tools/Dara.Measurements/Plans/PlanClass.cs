namespace Dara.Measurements.Plans;

// one class for every attempt, the first that fits from the top
public static class PlanClass
{
    // network, rate limit or timeout: says nothing about the model, so it is counted apart from the attempts
    public const string ProviderError = "provider_error";
    public const string NoPlan = "no_plan";
    public const string WrongDevice = "wrong_device";
    public const string WrongFunction = "wrong_function";
    public const string StepCount = "step_count";
    public const string WrongArgument = "wrong_argument";
    public const string Correct = "correct";

    public static readonly string[] All = [ProviderError, NoPlan, WrongDevice, WrongFunction, StepCount, WrongArgument, Correct];
}
