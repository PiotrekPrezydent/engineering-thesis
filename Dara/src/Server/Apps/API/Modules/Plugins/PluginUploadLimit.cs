using System.Text.RegularExpressions;
using Dara.Server.Apps.API.Common.Errors;
using Dara.Shared.Contracts.Errors;
using Dara.Shared.Contracts.Plugins;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace Dara.Server.Apps.API.Modules.Plugins;

// the size limit of an uploaded plugin file, from Plugins:MaxUploadBytes
public class PluginUploadOptions
{
    public const string Section = "Plugins";
    public const long DefaultMaxUploadBytes = 10 * 1024 * 1024;

    public long MaxUploadBytes { get; set; } = DefaultMaxUploadBytes;

    public long Limit => MaxUploadBytes > 0 ? MaxUploadBytes : DefaultMaxUploadBytes;

    public static IResult TooLarge(long limit)
    {
        return DomainProblems.Problem(StatusCodes.Status413PayloadTooLarge, ApiErrorCodes.FileTooLarge, $"The plugin file is larger than the limit of {limit} bytes ({limit / 1024.0 / 1024.0:0.##} MB)");
    }
}

// minimal apis bind the form (and antiforgery reads it) before any endpoint filter, so the two upload routes are
// guarded by a middleware in front of the pipeline: it sets the body limit of the request to the file limit plus a
// margin for the multipart framing and the name field, and answers 413 at once when Content-Length is above it
public class PluginUploadGuardStartupFilter(IOptions<PluginUploadOptions> options) : IStartupFilter
{
    private const long MultipartMargin = 64 * 1024;

    private static readonly Regex UploadPath = new(
        "^" + Regex.Escape(PluginRoutes.Collections) + "/[^/]+/plugins/?$|^" + Regex.Escape(PluginRoutes.Account) + "/[^/]+/releases/?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (!HttpMethods.IsPost(context.Request.Method) || !UploadPath.IsMatch(context.Request.Path.Value ?? ""))
                {
                    await nextMiddleware();
                    return;
                }

                var limit = options.Value.Limit;
                var allowed = limit + MultipartMargin;
                if (context.Request.ContentLength > allowed)
                {
                    await PluginUploadOptions.TooLarge(limit).ExecuteAsync(context);
                    return;
                }

                var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (feature is { IsReadOnly: false })
                    feature.MaxRequestBodySize = allowed;

                try
                {
                    await nextMiddleware();
                }
                catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge && !context.Response.HasStarted)
                {
                    // a body without Content-Length that grew above the limit while the form was read
                    await PluginUploadOptions.TooLarge(limit).ExecuteAsync(context);
                }
            });

            next(app);
        };
    }
}
