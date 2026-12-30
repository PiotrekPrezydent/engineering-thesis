using Microsoft.AspNetCore.Diagnostics;

namespace Dara.Storage.Api.Problems;

// an error of the disk as an answer: a file another program holds 409, a full disk, no rights or a missing drive 503. The
// cause has paths of the server in it, so it goes only to the log. Any other exception is left to the default handling
public sealed class DiskExceptionHandler : IExceptionHandler
{
    // ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION of windows
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);

    private readonly ILogger<DiskExceptionHandler> _logger;

    public DiskExceptionHandler(ILogger<DiskExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblem(exception);
        if (problem is null)
            return false;

        // asp.net core does not log an exception a handler took
        if (exception is not BadHttpRequestException)
            _logger.LogError(exception, "The disk failed {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

        await problem.ExecuteAsync(httpContext);
        return true;
    }

    private static IResult? ToProblem(Exception exception)
    {
        return exception switch
        {
            // a broken request is an io exception too, but the disk is fine
            BadHttpRequestException badRequest => StorageProblems.BadRequest(badRequest.StatusCode, badRequest.Message),
            IOException { HResult: SharingViolation or LockViolation } => StorageProblems.ObjectInUse(),
            IOException or UnauthorizedAccessException => StorageProblems.Unavailable(),
            _ => null
        };
    }
}
