using Dara.BuildingBlocks.Domain.Rules;

namespace Dara.BuildingBlocks.Domain.Exceptions;

public class BusinessRuleValidationException : BaseDomainException
{
    public IBusinessRule BrokenRule { get; }

    public BusinessRuleValidationException(IBusinessRule brokenRule) : base(brokenRule.Message)
    {
        BrokenRule = brokenRule;
    }
}
