using Dara.BuildingBlocks.Domain;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Dara.Contracts.Authorization;

namespace Dara.Api.Common.Authorization;

// broken rules of Authorization as problem details: no access management 403, a relation not granted through the api
// 400, a missing relation 404, a repeated grant 409, any other rule 400 with its name
public class AuthorizationProblems : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (BuisnessRuleValidationException exception)
        {
            return From(exception.BrokenRule);
        }
    }

    public static IResult Forbidden(string detail)
    {
        return Problem(StatusCodes.Status403Forbidden, AuthorizationErrorCodes.Forbidden, detail);
    }

    public static IResult From(IBuisnessRule rule)
    {
        return rule switch
        {
            GranterMustManageAccessRule => Forbidden(rule.Message),
            RelationMustBeGrantableRule => Problem(StatusCodes.Status400BadRequest, AuthorizationErrorCodes.RelationNotGrantable, rule.Message),
            RelationMustBeEstablishedRule => Problem(StatusCodes.Status404NotFound, AuthorizationErrorCodes.RelationNotFound, rule.Message),
            RelationCannotBeEstablishedTwiceRule => Problem(StatusCodes.Status409Conflict, AuthorizationErrorCodes.AlreadyRelated, rule.Message),
            _ => Problem(StatusCodes.Status400BadRequest, AuthorizationErrorCodes.RuleBroken, rule.Message, rule.GetType().Name)
        };
    }

    public static IResult Problem(int status, string code, string detail, string? rule = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (rule != null)
            extensions["rule"] = rule;

        return TypedResults.Problem(detail: detail, statusCode: status, extensions: extensions);
    }
}
