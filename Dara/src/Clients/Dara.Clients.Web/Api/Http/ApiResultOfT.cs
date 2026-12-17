namespace Dara.Clients.Web.Api.Http;

public sealed class ApiResult<T> : ApiResult
{
    public T? Value { get; init; }

    public static ApiResult<T> Success(T? value, int status = 200) => new() { Value = value, Status = status };
    public static new ApiResult<T> Fail(ApiProblem problem) => new() { Status = problem.Status, Problem = problem };
}
