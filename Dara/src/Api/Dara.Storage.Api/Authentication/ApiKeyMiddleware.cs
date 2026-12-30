using System.Security.Cryptography;
using System.Text;
using Dara.Storage.Api.Configuration;
using Dara.Storage.Api.Problems;

namespace Dara.Storage.Api.Authentication;

// every request needs one of the configured keys in the X-Api-Key header, otherwise 401
public sealed class ApiKeyMiddleware
{
    private const string ApiKeyHeader = "X-Api-Key";

    private readonly RequestDelegate _next;
    private readonly StorageOptions _options;

    public ApiKeyMiddleware(RequestDelegate next, StorageOptions options)
    {
        _next = next;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsAuthorized(context.Request))
        {
            await StorageProblems.Unauthorized().ExecuteAsync(context);
            return;
        }

        await _next(context);
    }

    private bool IsAuthorized(HttpRequest request)
    {
        var header = request.Headers[ApiKeyHeader].ToString();
        if (header.Length == 0)
            return false;

        var given = Encoding.UTF8.GetBytes(header);
        var ok = false;

        // every key is compared, so the time does not tell which one matched
        foreach (var key in _options.ApiKeys)
            ok |= given.Length == key.Length && CryptographicOperations.FixedTimeEquals(given, key);

        return ok;
    }
}
