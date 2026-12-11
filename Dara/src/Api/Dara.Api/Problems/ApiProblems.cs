using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Problems;

// problems the host answers itself (a null of a query, a refused permission, a header it does not take): ProblemDetails
// with the field code and the type /problems/{code}, the same shape as DomainExceptionHandler gives
public static class ApiProblems
{
    public static ProblemHttpResult NotFound(string code = CommonErrorCodes.NotFound)
    {
        return Of(StatusCodes.Status404NotFound, code, null);
    }

    public static ProblemHttpResult Forbidden()
    {
        return Of(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden, null);
    }

    public static ProblemHttpResult Conflict(string code, string? detail = null)
    {
        return Of(StatusCodes.Status409Conflict, code, detail);
    }

    public static ProblemHttpResult BadRequest(string code, string? detail = null)
    {
        return Of(StatusCodes.Status400BadRequest, code, detail);
    }

    public static ProblemHttpResult Of(int status, string code, string? detail, IDictionary<string, object?>? extensions = null)
    {
        var fields = new Dictionary<string, object?>(extensions ?? new Dictionary<string, object?>())
        {
            [ProblemFields.Code] = code
        };

        return TypedResults.Problem(detail: detail, statusCode: status, type: TypeOf(code), extensions: fields);
    }

    // a fixed relative address made of the code; nothing has to answer at it
    public static string TypeOf(string code)
    {
        return $"/problems/{code}";
    }
}
