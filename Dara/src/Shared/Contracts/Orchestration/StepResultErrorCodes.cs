namespace Dara.Shared.Contracts.Orchestration;

// the "code" of a refused step result: 400 a body that breaks the rules of StepResultRequest; an unknown step or a step
// of another client is 404 and a step that takes no result any more 409, with the codes of ApiErrorCodes
public static class StepResultErrorCodes
{
    public const string InvalidResult = "invalid_step_result";
}
