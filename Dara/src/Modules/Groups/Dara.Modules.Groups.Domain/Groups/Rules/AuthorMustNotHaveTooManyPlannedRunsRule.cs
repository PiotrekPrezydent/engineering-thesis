namespace Dara.Modules.Groups.Domain.Groups.Rules;

// one author must not fill the queue of its group with prompts. The limit is for one member in one group: another device or group of
// the same account has its own, and what all of them ask at once is held only by the number of model calls the server makes at a time;
// a plan that waits for a decision does not count
public class AuthorMustNotHaveTooManyPlannedRunsRule : IBusinessRule
{
    public const int MaxCount = 3;

    private readonly int _plannedRunsOfAuthor;

    public AuthorMustNotHaveTooManyPlannedRunsRule(int plannedRunsOfAuthor)
    {
        _plannedRunsOfAuthor = plannedRunsOfAuthor;
    }

    public string Message => $"The agent already plans {MaxCount} prompts of the author in this group, wait for a plan or cancel a run";

    public bool IsBroken()
    {
        return _plannedRunsOfAuthor >= MaxCount;
    }
}
