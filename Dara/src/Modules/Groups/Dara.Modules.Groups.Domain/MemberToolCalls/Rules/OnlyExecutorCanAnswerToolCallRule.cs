using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// a rule and not a permission: the relation of the executor reaches authorization later than a fast device answers
public class OnlyExecutorCanAnswerToolCallRule : IBusinessRule
{
    private readonly MemberId _executorId;
    private readonly MemberId _clientId;

    public OnlyExecutorCanAnswerToolCallRule(MemberId executorId, MemberId clientId)
    {
        _executorId = executorId;
        _clientId = clientId;
    }

    public string Message => "The tool call belongs to another client";

    public bool IsBroken()
    {
        return _executorId != _clientId;
    }
}
