using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;

namespace Dara.Api.Extensions;

// one way to limit attempts of a route: a named policy with a fixed window of one minute and the number of attempts
// from the section Auth of appsettings.json; more attempts get 429 too_many_requests. The part of the host that owns the
// route adds its policy and puts RequireRateLimiting(policy) on the route
public static class RateLimitExtensions
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    // countedBy: who shares the attempts, e.g. ClientAddress or the acting account
    public static WebApplicationBuilder AddAttemptLimit(this WebApplicationBuilder builder, string policy, string permitsSetting,
        int defaultPermits, Func<HttpContext, string> countedBy)
    {
        var permits = builder.GetPermits(permitsSetting, defaultPermits);

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = RefuseAsync;
            options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
                countedBy(context),
                _ => PerMinute(permits)));
        });

        return builder;
    }

    // a route has one policy, so a second way to count the same attempts is the global limiter, for the routes of that
    // policy only; the host has room for one such limit. It counts first: an attempt it refuses takes nothing from the policy
    public static WebApplicationBuilder AddSecondAttemptLimit(this WebApplicationBuilder builder, string policy, string permitsSetting,
        int defaultPermits, Func<HttpContext, string> countedBy)
    {
        var permits = builder.GetPermits(permitsSetting, defaultPermits);

        builder.Services.AddRateLimiter(options =>
        {
            if (options.GlobalLimiter is not null)
                throw new InvalidOperationException($"the global limiter is taken, {permitsSetting} cannot use it");

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == policy
                    ? RateLimitPartition.GetFixedWindowLimiter(countedBy(context), _ => PerMinute(permits))
                    : RateLimitPartition.GetNoLimiter(""));
        });

        return builder;
    }

    public static int GetPermits(this WebApplicationBuilder builder, string permitsSetting, int defaultPermits)
    {
        var permits = builder.Configuration.GetValue(permitsSetting, defaultPermits);
        if (permits <= 0)
            throw new InvalidOperationException($"{permitsSetting} must be positive");

        return permits;
    }

    public static FixedWindowRateLimiterOptions PerMinute(int permits)
    {
        return new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = Window,
            QueueLimit = 0
        };
    }

    // the same answer for a limit of a route and for one an endpoint filter counts
    public static ProblemHttpResult Refuse(HttpContext context, RateLimitLease lease)
    {
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        return ApiProblems.Of(StatusCodes.Status429TooManyRequests, CommonErrorCodes.TooManyRequests, "too many attempts, try again later");
    }

    private static async ValueTask RefuseAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        await Refuse(context.HttpContext, context.Lease).ExecuteAsync(context.HttpContext);
    }

    // the address of the caller; behind a proxy of the section ForwardedHeaders the one the proxy gives. A caller with ipv6
    // has a whole /64 network and can change the address in it at will, so the network is counted
    public static string ClientAddress(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
            return "unknown";

        // the same ipv4 caller on a socket that takes both versions
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }
}
