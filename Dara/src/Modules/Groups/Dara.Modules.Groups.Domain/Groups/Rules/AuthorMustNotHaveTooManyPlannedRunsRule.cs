namespace Dara.Modules.Groups.Domain.Groups.Rules;

// the server calls the model for a few runs at a time, so one member must not fill the queue of all groups; a plan that waits
// for a decision takes no place there and does not count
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
