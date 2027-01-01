using Dara.BuildingBlocks.Domain.Exceptions;

namespace Dara.BuildingBlocks.Domain.Rules;

public static class BusinessRules
{
    // the entities check their rules through this, a handler only a rule about something that is not there or not loaded
    // (a missing client, the access of the caller) or that the domain never sees (a plain key)
    public static void Check(IBusinessRule rule)
    {
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);
    }
}
