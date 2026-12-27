namespace Dara.Measurements.Plans;

// one class for every attempt, the first that fits from the top
public static class PlanClass
{
    // network, rate limit or a fault of the provider: says nothing about the model, so it is counted apart from the attempts
    public const string ProviderError = "provider_error";

    // no plan within the time limit of the server: the user got nothing, so it is a failed attempt
    public const string Timeout = "timeout";
    public const string NoPlan = "no_plan";
    public const string WrongDevice = "wrong_device";
    public const string WrongFunction = "wrong_function";
    public const string StepCount = "step_count";
    public const string WrongArgument = "wrong_argument";
    public const string Correct = "correct";

    public static readonly string[] All = [ProviderError, Timeout, NoPlan, WrongDevice, WrongFunction, StepCount, WrongArgument, Correct];
}
