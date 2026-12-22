using System.Text.Json;
using Dara.Api.Extensions;
using Dara.Contracts.Identity.Requests;
using Dara.Modules.Identity.Application.UserSessions.Authentication;
using Microsoft.AspNetCore.RateLimiting;

namespace Dara.Api.Modules.Identity.SignIn;

// before the rate limiter: the limit of the password sign-in counts per login, the login is in the body and the limiter
// cannot wait for a body. So the body is read here, kept in memory and read again by the endpoint, with the same json
// options, so both see the same login. A wrong body has no login here and gets its 400 in the endpoint
public sealed class AccountLoginMiddleware
{
    private readonly RequestDelegate _next;

    public AccountLoginMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var limit = context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>();
        if (limit?.PolicyName == IdentityApi.PasswordRateLimit)
            context.Features.Set(new AttemptedAccount(await ReadLoginAsync(context)));

        await _next(context);
    }

    private static async Task<string?> ReadLoginAsync(HttpContext context)
    {
        var request = context.Request;
        if (!request.HasJsonContentType())
            return null;

        request.EnableBuffering();
        try
        {
            var body = await request.ReadFromJsonAsync<SignInAccountRequest>(context.RequestAborted);
            return AccountLogin.Normalize(body?.Login);
        }
        catch (JsonException)
        {
            return null;
        }
        finally
        {
            request.Body.Position = 0;
        }
    }
}
