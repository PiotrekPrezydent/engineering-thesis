using System.Text.Json;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.Refusals;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Dara.Api.Problems;

// the one way from a refusal of a module to an answer: a broken rule and an exception of a module by RefusalMap, a
// missing entity 404, a lost race for a unique key 409 (the code of the module's index or already_exists), a changed
// aggregate 409 concurrency_conflict, a bad request of asp.net core (a wrong body, a query value of the wrong type)
// invalid_request with its own status, usually 400 (UseExceptionHandler would make it 500). Any other exception is left
// to the default handling: 500 without details. A failure of another server (502, 503) is logged with its cause, which the
// answer never tells
public sealed class DomainExceptionHandler : IExceptionHandler
{
    private readonly RefusalMap _map;
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<DomainExceptionHandler> _logger;

    public DomainExceptionHandler(RefusalMap map, IProblemDetailsService problemDetails, ILogger<DomainExceptionHandler> logger)
    {
        _map = map;
        _problemDetails = problemDetails;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblem(exception);
        if (problem is null)
            return false;

        // asp.net core does not log an exception a handler took
        if (problem.Status >= StatusCodes.Status500InternalServerError)
            _logger.LogWarning(exception, "Request {Method} {Path} answered {Status}", httpContext.Request.Method, httpContext.Request.Path, problem.Status);

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private ProblemDetails? ToProblem(Exception exception)
    {
        switch (exception)
        {
            case BusinessRuleValidationException broken:
            {
                var rule = broken.BrokenRule;
                var entry = _map.FindRule(rule);
                return entry is null
                    ? Create(StatusCodes.Status400BadRequest, CommonErrorCodes.RuleBroken, rule.Message,
                        new Dictionary<string, object?> { [ProblemFields.Rule] = rule.GetType().Name })
                    // the message would tell a resource the caller may not know about from one that does not exist
                    : Create(StatusOf(entry.Kind), entry.Code, entry.Code == CommonErrorCodes.NotFound ? null : rule.Message);
            }
            case EntityNotFoundException:
                return Create(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound, null);
            case UniqueConstraintViolationException unique:
                return Create(StatusCodes.Status409Conflict, _map.FindUniqueIndexCode(unique.IndexName) ?? CommonErrorCodes.AlreadyExists, null);
            case ConcurrencyConflictException:
                return Create(StatusCodes.Status409Conflict, CommonErrorCodes.ConcurrencyConflict, "the resource changed in the meantime, try again");
            case BadHttpRequestException badRequest:
                // the serializer names the field that is missing or wrong
                return Create(badRequest.StatusCode, CommonErrorCodes.InvalidRequest, (badRequest.InnerException as JsonException)?.Message ?? badRequest.Message);
        }

        if (_map.FindException(exception) is { } mapped)
            return Create(StatusOf(mapped.Refusal.Kind), mapped.Refusal.Code, exception.Message, mapped.Fields);

        return null;
    }

    private static int StatusOf(RefusalKind kind)
    {
        return kind switch
        {
            RefusalKind.Invalid => StatusCodes.Status400BadRequest,
            RefusalKind.Forbidden => StatusCodes.Status403Forbidden,
            RefusalKind.NotFound => StatusCodes.Status404NotFound,
            RefusalKind.Conflict => StatusCodes.Status409Conflict,
            RefusalKind.TooLarge => StatusCodes.Status413PayloadTooLarge,
            RefusalKind.BadDependency => StatusCodes.Status502BadGateway,
            RefusalKind.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "refusal has no status")
        };
    }

    private static ProblemDetails Create(int status, string code, string? detail, IDictionary<string, object?>? extensions = null)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Type = ApiProblems.TypeOf(code),
            Detail = detail
        };

        if (extensions is not null)
        {
            foreach (var (key, value) in extensions)
                problem.Extensions[key] = value;
        }

        problem.Extensions[ProblemFields.Code] = code;
        return problem;
    }
}
