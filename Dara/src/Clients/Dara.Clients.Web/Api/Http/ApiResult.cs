namespace Dara.Clients.Web.Api.Http;

// the outcome of one call: Ok or a Problem, never an exception for a refused request
public class ApiResult
{
    public bool Ok => Problem is null;
    public int Status { get; init; }
    public ApiProblem? Problem { get; init; }

    public static ApiResult Success(int status = 200) => new() { Status = status };
    public static ApiResult Fail(ApiProblem problem) => new() { Status = problem.Status, Problem = problem };
}
