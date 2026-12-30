using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Domain.Rules;
using Xunit;

namespace Dara.Testing;

// a refusal counts only with the rule that refused, any other broken rule fails the test
public static class BusinessRuleAssert
{
    public static TRule AssertBroken<TRule>(Action action) where TRule : IBusinessRule
    {
        var exception = Assert.Throws<BusinessRuleValidationException>(action);
        return Assert.IsType<TRule>(exception.BrokenRule);
    }

    public static async Task<TRule> AssertBrokenAsync<TRule>(Func<Task> action) where TRule : IBusinessRule
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleValidationException>(action);
        return Assert.IsType<TRule>(exception.BrokenRule);
    }
}
