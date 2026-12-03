using Dara.Api.Common.Errors;
using Dara.Contracts.Errors;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Api.Modules.Plugins;

// the file storage server behind an upload or a download: unreachable or failing is 503, a file that differs from the
// database is 502; the detail names the server, never its address or credentials
public class PluginFileProblems : IEndpointFilter
{
    private readonly ILogger<PluginFileProblems> _logger;

    public PluginFileProblems(ILogger<PluginFileProblems> logger)
    {
        _logger = logger;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (FileStorageUnavailableException exception)
        {
            _logger.LogWarning(exception, "File storage server {Server} is unavailable", exception.ServerName);
            return DomainProblems.Problem(StatusCodes.Status503ServiceUnavailable, ApiErrorCodes.FileStorageUnavailable,
                $"File storage server '{exception.ServerName}' is unavailable, try again later");
        }
        catch (ReleaseFileMismatchException exception)
        {
            _logger.LogWarning("Plugin file {Hash} on the file storage server differs from the database: sha-256 {ActualHash}, {Size} bytes",
                exception.Hash, exception.ActualHash, exception.Size);
            return DomainProblems.Problem(StatusCodes.Status502BadGateway, ApiErrorCodes.PluginFileMismatch,
                $"Plugin file {exception.Hash} on the file storage server differs from the database");
        }
    }
}
