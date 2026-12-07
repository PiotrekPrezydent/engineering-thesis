namespace Dara.Api.Extensions;

// the account panel (Dara.Clients.Web) served by the host at the root
public static class PanelExtensions
{
    // the files of the panel from the build output outside development (the test host); Development does it alone
    // and a published app has no runtime manifest, so this does nothing there
    public static WebApplicationBuilder AddPanel(this WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
            builder.WebHost.UseStaticWebAssets();

        return builder;
    }

    // the panel lived under /panel/ before; old links and bookmarks go to its start page at the root
    public static WebApplication UsePanelRedirect(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/panel", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.Redirect("/");
                return;
            }

            await next(context);
        });

        return app;
    }

    // the panel files and its deep links need no session (the fallback policy requires one); its pages are only /,
    // /login and /my/..., so an unknown api path stays a 401 or 404 of the api and never becomes the index of the panel
    public static WebApplication MapPanel(this WebApplication app)
    {
        app.MapStaticAssets().AllowAnonymous();
        app.MapFallbackToFile("/", "index.html").AllowAnonymous();
        app.MapFallbackToFile("login", "index.html").AllowAnonymous();
        app.MapFallbackToFile("my/{*path:nonfile}", "index.html").AllowAnonymous();
        // a missing file under /my (a dot in the last segment) is a plain 404, not the 401 of the fallback policy
        app.MapFallback("my/{*path}", () => Results.NotFound()).AllowAnonymous();

        return app;
    }
}
