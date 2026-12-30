using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// the call of a device that is gone from the group is taken back a moment later, until then its answer is refused
public class ExecutorMustBeInGroupRule : IBusinessRule
{
    private readonly MemberId _executorId;
    private readonly IReadOnlyCollection<MemberId> _memberIds;

    public ExecutorMustBeInGroupRule(MemberId executorId, IReadOnlyCollection<MemberId> memberIds)
    {
        _executorId = executorId;
        _memberIds = memberIds;
    }

    public string Message => "The device is no longer in the group of the tool call";

    public bool IsBroken()
    {
        return !_memberIds.Contains(_executorId);
    }
}
