using Microsoft.Net.Http.Headers;

namespace Dara.Api.Extensions;

// what a browser may do with the answers of the host: load and call only this server, never guess another type of a file,
// never show the panel inside another page, and outside development come back only over https
public static class SecurityHeadersExtensions
{
    // the runtime of the panel compiles webassembly, its icon is a data: address
    private const string Policy =
        "default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; connect-src 'self'; " +
        "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        // on the start of the answer, because the exception handler clears the headers set before
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
                context.Response.Headers[HeaderNames.ContentSecurityPolicy] = Policy;
                return Task.CompletedTask;
            });
            return next(context);
        });

        // only in answers over https and never for localhost
        if (!app.Environment.IsDevelopment())
            app.UseHsts();

        return app;
    }
}
